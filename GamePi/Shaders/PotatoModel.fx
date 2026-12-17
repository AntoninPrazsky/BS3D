//GamePi's Potato tier (#789): the one effect every InstancedModelRenderer draws with on the Raspberry Pi, in place of
//Prazsky.Shaders' InstancedModel.fx - the balls, the island, the gun, the ceiling's glass, the drain, the wordmark.
//
//Not a port of InstancedModel.fx and not trying to be one: that effect is Shader Model 5.0 with 35 techniques and
//about 150 uniforms, none of which MojoShader can take, and on V3D its relief marches alone would cost more than a
//whole Potato frame. This is its LIGHTING MODEL, kept - the same three-light rig the host tints from the sky dome,
//the same hemisphere ambient and occlusion from the instance stream, the same Blinn-Phong and Fresnel environment,
//so a scene's light reads the same - with everything a surface does on top of it given up: no relief, no ball
//patterns or materials (every BallShading is one lit, coloured ball, the lava's glow aside), no shadows, no clouds, no
//refraction. The scene's own point lights it keeps (#795), at the vertex, because on the scenes whose dome is dark they
//are the light. InstancedModelRenderer recognises this effect by its techniques and draws through DrawPotato, which
//sets the uniforms below and no others but the scene's lamps (SceneLights pushes those, once a frame, for every draw);
//a uniform named here that a draw does not set keeps the value the last draw left, so DrawPotato sets every one each
//draw, as InstancedModelRenderer.Draw does on the desktop.
//
//The instance stream is InstancedModel.fx's exactly (ModelInstance, 92 bytes): the world matrix's four rows in
//TEXCOORD1-4, the occluder direction and base occlusion in TEXCOORD5, the dissolve in TEXCOORD6, the ripple in
//TEXCOORD7 and the seed in TEXCOORD8 (which ball it is, for the gem's roll, #1382; no effect here reads it). Every effect here ends in PotatoOutput.fxh's ToDisplay: there is no HDR target to tonemap later.

#include "PotatoOutput.fxh"

float4x4 View;
float4x4 Projection;
float3 EyePosition;

//WHAT IS CONSTANT OVER A DRAW IS COMPUTED BY THE CPU (#804). MonoGame compiles an effect with no preshader, so an
//expression of uniforms alone written in a pixel shader runs for every PIXEL: the sRGB decode of five material colours, the
//hemisphere's two lerps, the reflectance, the roughness, a ball's crust, its emission and its ripple's flash were about a
//fifth of the 390 instructions a ball's pixel cost on the Pi's V3D (shaderdb, #801). InstancedModelRenderer.DrawPotato now
//does that arithmetic once a draw, in the same order and with the same constants, and hands over its results - so the
//uniforms below are those results, and none of them is an authored colour any more.
//
//The material, LINEAR: decoded as PotatoOutput.fxh's SrgbToLinear decodes (Hejl's fit), the diffuse premultiplied by alpha
//BEFORE the decode, as BasicEffect premultiplies on the CPU and as InstancedModel.fx's ShadePixel reads it
float4 DiffuseColor;
float3 EmissiveColor;
float3 SpecularColor;
float SpecularPower;

//The light rig, linear (LinearLightRig): the positional key light, and the fill and back lights by direction
float3 KeyLightPosition;
float3 DirLight0DiffuseColor;
float3 DirLight0SpecularColor;
float3 DirLight1Direction;
float3 DirLight1DiffuseColor;
float3 DirLight1SpecularColor;
float3 DirLight2Direction;
float3 DirLight2DiffuseColor;
float3 DirLight2SpecularColor;
float DirLightStrength;

//The scene's own point lights (#795): SceneLights pushes them here under the desktop's names and sizes (its arrays are
//MaxLights long, and SetValue writes every element), linear radiance, a range where each has fallen to nothing
#define MAX_SCENE_LIGHTS 8
float3 SceneLightPosition[MAX_SCENE_LIGHTS];
float3 SceneLightColor[MAX_SCENE_LIGHTS];
float SceneLightRange[MAX_SCENE_LIGHTS];
int SceneLightCount;

//The hemisphere, multiplied out. The dome's light from a direction is lerp(Ground, Sky, y / 2 + 1 / 2), which is its
//middle plus half its range times y - so the ambient a normal takes is AmbientMid + AmbientTilt * normal.y, both already
//times the material's linear ambient colour, and what a mirror direction shows is EnvironmentMid + EnvironmentTilt * its y,
//the tilt already scaled by how sharp the surface is (a rough one reflects the dome's average, which is its middle).
float3 AmbientMid;
float3 AmbientTilt;
float3 EnvironmentMid;
float3 EnvironmentTilt;

//The Fresnel reflectance, both already times SpecularAmbientStrength: at the normal (lerp(0.04 * specular, specular,
//Metalness)), and what a grazing view adds to it (max(1, that) - that), which the fifth power of (1 - facing) scales
float3 Reflectance;
float3 ReflectanceRise;

//The floor the ground occlusion fades towards
float GroundHeight;

float TwoSidedNormals;
float SpecularAlphaWeight;
float3 EmissiveTint;

//The island's stone (PotatoTextured): the same detail texture as the desktop's triplanar, tapped once from above
//and once from the side instead of three times, and with none of its relief, dust, bands or joints
texture Texture;
sampler2D TextureSampler = sampler_state
{
    Texture = <Texture>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = Linear;
    AddressU = Wrap;
    AddressV = Wrap;
};
float DetailScale;
float DetailStrength;
float DetailBoost;

//What every ball is whatever it is made of (BallCommon.fxh) - its colour, its heartbeat, its ripple - as DrawPotato
//multiplied it out from the ball's linear colour ("primary" below is SrgbToLinear of the tint it is drawn with):
//
//  BallCrust          what the light falls on. primary for every style but the lava (#795), whose colour is its own glow:
//                     a near-black crust, primary * tint * dark + dark * (1 - tint), BallLava.fxh's LavaCrustTint and Dark.
//  BallEmissionStill  primary * EmissiveStrength * StillEmission * (1 - PulseDepth): the resting glow, which the pixel
//                     occludes squared (#303).
//  BallEmissionBeat   primary * EmissiveStrength * StillEmission * PulseDepth: what the heartbeat adds, unoccluded.
//  BallGlowStill and
//  BallGlowBeat       the lava's seams as their average over the ball (#795): its hue cut by LavaHuePower, as bright as its
//                     tint's luminance lets it, times (1 - PulseDepth) and times PulseDepth, occluded linearly. Zero for
//                     every other style.
//  BallFlash          the landing ripple (#331): lerp(primary / its peak, 1, 1/2) * RippleStrength.
//  BallAlarm          the ceiling's alarm: rgb the colour a ball is carried towards (RippleAlarmColor * 1.7), a how far a
//                     full ripple carries it (0.95). Both ripples are zero when RippleStrength is.
//  PulsePhase         xyz PulseDirection / PulseWavelength, w PulseTime * PulseSpeed: the heartbeat's phase at a point is
//                     w - dot(point, xyz), taken at the VERTEX (PotatoBallVS), its two exp with it.
float3 BallCrust = float3(1, 1, 1);
float3 BallEmissionStill;
float3 BallEmissionBeat;
float3 BallGlowStill;
float3 BallGlowBeat;
float3 BallFlash;
float4 BallAlarm;
float4 PulsePhase;

//A KIND'S FIGURE (#863), read by PotatoBallKind and PotatoBallCutter alone - the ordinary ball's program does not know
//these, so it pays nothing for them: x which figure (1 the acid's filled lower half, 2 the sick ball's one-sided crust, 3
//the gravity well's eye), y its level or threshold, z its strength, w its edge or ring; KindGlow the figure's own colour,
//linear; KindAxis the world direction the crust faces. The Cutter's saw face reads them its own way (see PotatoBallCutter).
float4 KindFigure;
float3 KindGlow;
float3 KindAxis;

//How wide one cell of the dissolve's dither is, in back-buffer pixels: BallCommon.fxh's DissolvePixelSize, the one
//uniform the dithered draw reads (#794)
float DissolvePixelSize = 1;

//The ball's rim (#804, PotatoBallRim below): x the world units one pixel of the target spans at a clip w of 1
//(2 / (Projection._22 * the target's height)), y the sphere mesh's radius in its own units, z the share of its radius the
//mesh's outline may fall short of the true circle (1 - cos(pi / slices): the strip reaches that far inside the limb, and a
//pixel more), w the ramp's width in pixels. And the secant of half a segment of the strip, which its outer row is pushed
//out by so that the CHORD between two of its vertices still covers the ramp.
float4 RimShape = float4(0.001, 0.5, 0.01, 1);
float RimSecant = 1.02;

//The fins (#804, PotatoFinLit and PotatoFinTextured below): x and y half the target's width and height in pixels, z the
//ramp's width in pixels
float4 FinShape = float4(960, 540, 1, 0);

//The drain's band (#804, PotatoBand below): x the height off its surface at which a run's fade ends, y 1 when the pit
//sheath is under the collar this frame (the host sets both from FunnelRimsMesh's figures and the scene)
float2 BandSeam = float2(0.004, 0);

struct VertexInput
{
    float4 Position : POSITION0;
    float3 Normal : NORMAL0;
};

struct InstanceInput
{
    float4 WorldRow1 : TEXCOORD1;
    float4 WorldRow2 : TEXCOORD2;
    float4 WorldRow3 : TEXCOORD3;
    float4 WorldRow4 : TEXCOORD4;
    float4 Custom : TEXCOORD5;
    float Dissolve : TEXCOORD6;
    float Ripple : TEXCOORD7;
};

struct VertexOutput
{
    float4 Position : POSITION0;
    float3 WorldPosition : TEXCOORD0;
    float3 WorldNormal : TEXCOORD1;
    float4 OcclusionData : TEXCOORD2;
    //x the dissolve, y the ripple, z the heartbeat (0 for everything that is not a ball)
    float3 DissolveRipple : TEXCOORD3;
    float3 SceneDiffuse : TEXCOORD4;
    float3 SceneSpecular : TEXCOORD5;
};

//The normal by the world matrix's cofactor, as Common.fxh's NormalToWorld: right under a non-uniform scale and a
//mirror. The desktop's Bone is always identity (every mesh is procedural), so it is left out.
float3 NormalToWorld(float3 objectNormal, float3 r0, float3 r1, float3 r2)
{
    float3 c0 = cross(r1, r2);
    float3 normal = objectNormal.x * c0 + objectNormal.y * cross(r2, r0) + objectNormal.z * cross(r0, r1);

    return normalize(dot(r0, c0) < 0.0 ? -normal : normal);
}

//Lighting.fxh's AddSceneLights, run PER VERTEX (PotatoVS) and interpolated: per pixel, six lamps took the volcano and the
//neon city from 21 to 34 ms a frame on the Pi, and a scene with none paid 1.4 ms on Girandole for the eight branches alone.
//Unrolled, each slot its own code behind a branch on the count (uniform for the whole draw), so the array indices are
//constants: a loop indexing three arrays by its counter is the dynamic indexing mgfxc and MojoShader disagree about (see
//compile.ps1). The specular is the same arithmetic at the vertex, a broad highlight rather than a sharp one.
void AddSceneLights(float3 worldPosition, float3 normal, float3 eye, inout float3 diffuse, inout float3 specular)
{
    [unroll]
    for (int i = 0; i < MAX_SCENE_LIGHTS; i++)
    {
        [branch]
        if (i < SceneLightCount)
        {
            float3 toLight = SceneLightPosition[i] - worldPosition;
            float dist = length(toLight);
            float3 towardsLight = toLight / max(dist, 1e-4);

            //Quadratic to the light's range, as the desktop's: fades gently and dies at the edge
            float atten = saturate(1.0 - dist / SceneLightRange[i]);
            atten *= atten;

            diffuse += SceneLightColor[i] * (saturate(dot(normal, towardsLight)) * atten);

            float dotH = saturate(dot(normal, normalize(towardsLight + eye)));
            specular += SceneLightColor[i] * (pow(dotH, SpecularPower) * atten);
        }
    }
}

VertexOutput PotatoVS(VertexInput input, InstanceInput instance)
{
    VertexOutput output;

    float4x4 world = float4x4(instance.WorldRow1, instance.WorldRow2, instance.WorldRow3, instance.WorldRow4);
    float4 worldPosition = mul(input.Position, world);

    output.WorldPosition = worldPosition.xyz;
    output.Position = mul(mul(worldPosition, View), Projection);
    output.WorldNormal = NormalToWorld(input.Normal, instance.WorldRow1.xyz, instance.WorldRow2.xyz, instance.WorldRow3.xyz);
    output.OcclusionData = instance.Custom;
    output.DissolveRipple = float3(instance.Dissolve, instance.Ripple, 0);

    //The scene's own lamps (#795), at the vertex: see AddSceneLights. The side facing the eye for an open surface, as Shade
    float3 normal = normalize(output.WorldNormal);
    float3 eye = normalize(EyePosition - output.WorldPosition);
    if (TwoSidedNormals > 0 && dot(normal, eye) < 0) normal = -normal;

    output.SceneDiffuse = 0;
    output.SceneSpecular = 0;
    AddSceneLights(output.WorldPosition, normal, eye, output.SceneDiffuse, output.SceneSpecular);

    return output;
}

//Lighting.fxh's AddLight: a hard terminator, Blinn-Phong on the lit side only
void AddLight(float3 towardsLight, float3 lightDiffuse, float3 lightSpecular, float3 normal, float3 eye,
    inout float3 diffuse, inout float3 specular)
{
    float dotL = dot(normal, towardsLight);
    float lit = step(0, dotL);

    diffuse += lightDiffuse * (dotL * lit);

    float dotH = max(dot(normal, normalize(towardsLight + eye)), 0);
    specular += lightSpecular * pow(dotH * lit, SpecularPower);
}

//Lighting.fxh's SurfaceOcclusion and its constants: the instance's own occluder, and the ground's
float SurfaceOcclusion(float3 worldPosition, float3 normal, float4 occlusionData)
{
    float occlusion = saturate(occlusionData.w - 1.1 * max(0, dot(normal, occlusionData.xyz)));
    float groundProximity = saturate(1 - (worldPosition.y - GroundHeight) / 2.0);

    return saturate(occlusion - 0.55 * groundProximity * saturate(-normal.y));
}

//What a surface puts on the screen, in two parts, because the desktop adds two kinds of light. Covered is the surface
//itself over the share of the pixel it covers, premultiplied by its alpha as the material is. Added is light laid OVER
//the background whatever the surface's alpha - its EmissiveTint (the ceiling's alarm flash, which on a half-clear plate
//must still read full red) and the share of its specular and reflections SpecularAlphaWeight leaves unscaled (the
//crystal cup's glints, #228). The desktop's resolve curves the sum; folding both into one premultiplied colour and
//curving that capped the added light at the surface's alpha (#789's review).
struct Shaded
{
    float4 Covered;
    float3 Added;
    //The surface's occlusion, which a ball's emission is occluded by too
    float Occlusion;
};

//Lighting.fxh's ShadePixel without its clouds, shadows and per-surface specular: the key, fill and back
//lights, the occluded hemisphere, the specular and the Fresnel environment, in linear radiance.
//
//onPixel is a constant at every call: true from a pixel shader, false from the one vertex shader that shades (the fins',
//PotatoFinVS), where there is no neighbouring pixel to take the facing's change from.
Shaded Shade(float3 worldPosition, float3 rawNormal, float4 occlusionData, float3 texRgb, float3 sceneDiffuse,
    float3 sceneSpecular, bool onPixel)
{
    float3 eye = normalize(EyePosition - worldPosition);
    float3 normal = normalize(rawNormal);

    //An open surface lit from behind (the drain's glass and its pit): the side facing the eye. By the eye rather than
    //by VFACE, which on DesktopGL follows whatever cull state the previous draw left (#785's renderer audit).
    if (TwoSidedNormals > 0 && dot(normal, eye) < 0) normal = -normal;

    float3 diffuse = 0;
    float3 specular = 0;
    AddLight(normalize(KeyLightPosition - worldPosition), DirLight0DiffuseColor, DirLight0SpecularColor, normal, eye, diffuse, specular);
    AddLight(-DirLight1Direction, DirLight1DiffuseColor, DirLight1SpecularColor, normal, eye, diffuse, specular);
    AddLight(-DirLight2Direction, DirLight2DiffuseColor, DirLight2SpecularColor, normal, eye, diffuse, specular);
    diffuse *= DirLightStrength;
    specular *= DirLightStrength;

    //The scene's lamps, from the vertex; not scaled by the rig's strength, as on the desktop: a lamp is not the sky
    diffuse += sceneDiffuse;
    specular += sceneSpecular;

    float occlusion = SurfaceOcclusion(worldPosition, normal, occlusionData);
    float burial = saturate((0.45 - occlusionData.w) / 0.35);
    float diffuseOcclusion = lerp(0.6, 1.0, occlusion) * lerp(1.0, 0.4, burial);

    Shaded shaded;
    shaded.Occlusion = occlusion;
    shaded.Covered = float4((diffuse * DiffuseColor.rgb * diffuseOcclusion
        + (AmbientMid + AmbientTilt * normal.y) * occlusion
        + EmissiveColor) * texRgb, DiffuseColor.a);

    //The specular and the environment: the sky dome reflected, rough surfaces seeing its average. The mirror direction
    //is reflect(-eye, normal), and its height is all the dome's gradient asks of it.
    float towardsEye = dot(normal, eye);
    float3 environment = EnvironmentMid + EnvironmentTilt * (2 * towardsEye * normal.y - eye.y);

    //How squarely the surface faces the eye, never less than it turns across half this pixel (#804). The Fresnel term
    //below is the fifth power of what is left, so within the last fifth of a pixel of a silhouette it climbs to 1: a pixel
    //whose centre happens to fall there is the dome's full reflection, its neighbour along the outline is not, and the
    //edge is a broken bright line that is the sampling's and not the surface's. What a pixel shows is the surface
    //across its whole width; half its own change in facing is the middle of that, and nowhere else is it reached.
    float facing = saturate(towardsEye);
    if (onPixel) facing = max(facing, 0.5 * fwidth(facing));

    //Schlick's fifth power, as three products: a pow of a constant exponent is a log and an exp on this GPU
    float grazing = 1 - facing;
    float grazing2 = grazing * grazing;
    float3 fresnel = Reflectance + ReflectanceRise * (grazing2 * grazing2 * grazing);
    float3 glints = (specular * SpecularColor + environment * fresnel) * occlusion;

    //The desktop scales them by lerp(1, alpha, SpecularAlphaWeight): this splits that same total into the share the
    //alpha scales (covered) and the share it does not (added)
    shaded.Covered.rgb += glints * (SpecularAlphaWeight * DiffuseColor.a);
    shaded.Added = glints * (1 - SpecularAlphaWeight) + EmissiveTint;

    return shaded;
}

//The two parts onto the 8-bit back buffer, premultiplied for BlendState.AlphaBlend: the surface curved with its own added
//light over the share it covers, and the added light curved alone over the share the background shows through. Opaque
//(the uniform alpha is 1, so the branch is the same for the whole draw) is the first term alone.
//X4000 left on purpose: it is the early return, and both ways out return a value.
float4 ToScreen(Shaded shaded)
{
    float alpha = shaded.Covered.a;
    float3 surface = ToDisplay(shaded.Covered.rgb / max(alpha, 1e-4) + shaded.Added);

    [branch]
    if (alpha < 0.999)
        return float4(surface * alpha + ToDisplay(shaded.Added) * (1 - alpha), alpha);

    return float4(surface, 1);
}

float4 LitPS(VertexOutput input) : COLOR0
{
    return ToScreen(Shade(input.WorldPosition, input.WorldNormal, input.OcclusionData, 1, input.SceneDiffuse, input.SceneSpecular, true));
}

//The island's stone at a place: what the detail texture multiplies the surface by there
float3 StoneDetail(float3 worldPosition, float3 normal)
{
    //Triplanar, as the desktop's: three taps, one along each world axis, blended by the sharpened normal. Each tap is
    //sampled from its own continuous coordinates - choosing ONE side projection per pixel before sampling (the first
    //cut, two taps) left a seam where the choice flipped and a lowest-mip column along it (#789's review)
    float3 blend = normal * normal;
    blend *= blend;
    blend /= blend.x + blend.y + blend.z;
    float3 p = worldPosition * DetailScale;
    float3 detail
        = SrgbToLinear(tex2D(TextureSampler, p.zy).rgb) * blend.x
        + SrgbToLinear(tex2D(TextureSampler, p.xz).rgb) * blend.y
        + SrgbToLinear(tex2D(TextureSampler, p.xy).rgb) * blend.z;

    return lerp(float3(1, 1, 1), detail * DetailBoost, DetailStrength);
}

float4 TexturedPS(VertexOutput input) : COLOR0
{
    float3 normal = normalize(input.WorldNormal);

    return ToScreen(Shade(input.WorldPosition, normal, input.OcclusionData, StoneDetail(input.WorldPosition, normal),
        input.SceneDiffuse, input.SceneSpecular, true));
}

//THE FINS (#804): a ball's rim (PotatoBallRim, below) for a surface whose outline is not a formula - the island, the
//drain, the ceiling's plate, the gun. EdgeFinMesh lays a quad, collapsed, on every edge of the mesh that can ever be an
//outline; here it is opened by FinShape.z pixels, outwards on the screen, where the edge IS one from this eye, and its
//alpha falls from 1 on the edge to 0 at its far side: the coverage of a pixel by the surface, blended (after the mesh, depth-
//tested, not depth-written) over what is really beyond the edge. The mesh grows by half a pixel.
//
//WHICH EDGES OPEN, decided per vertex from the two faces that meet at the edge (EdgeFinMesh.Owner is this rule on the
//CPU, and is what the tests hold): an OUTLINE - one face towards the eye and one away - belongs to the face that shows,
//and opens away from it. A CREASE - a hard convex edge, both faces showing - belongs to the face whose neighbour falls
//away from the edge as the eye sees it: the fin lies at the edge's own depth, over that neighbour's first pixel, and
//for a convex edge at least one of the two always qualifies. A CONCAVE crease, both faces showing, belongs to the face
//that faces the eye less, and its fin lies in the other's plane (both come towards the eye from the edge, so at the
//edge's depth it would be behind either), drawn with a decal's depth bias. Every other edge stays collapsed, a triangle of no
//area that costs its vertices' positions - and on V3D, whose binning runs this shader's position half for every vertex
//it is handed, that was the whole price of the fins (+1.05 to +1.43 ms). So a draw of one instance is handed only the
//fins the CPU found could be open (EdgeFinMesh.SelectLive), and this decides again for each of those.
//
//The colour is the surface's own at the edge, so a fin is the last pixel of its face carried one pixel on - and it is
//worked out AT THE VERTEX, by the very Shade the mesh's pixel shader calls. A fin is a pixel wide and its two rows stand
//at one place on the surface, so nothing changes across it and along it the two ends' colours are all there is; and the
//Pi measured what shading it per pixel cost: a third of a millisecond for a strip that thin, because a triangle half a
//pixel wide is shaded over every two-by-two block it touches (the mesh's own pixel shader is 274 to 329 instructions on
//V3D). What is left to the pixel is the coverage - and, for the island's stone, the detail texture, which cannot be
//read at a vertex here: the surface's light comes down in the two parts the texture does and does not multiply.
struct FinInput
{
    //xyz this end of the edge, w the row: 0 on the edge, 1 pushed out
    float4 Position : POSITION0;
    //xyz the other end, w 1 for a crease that opens when both faces show
    float4 Other : TEXCOORD0;
    float3 FaceA : NORMAL0;
    float3 FaceB : NORMAL1;
    float3 ShadeA : TANGENT0;
    float3 ShadeB : BINORMAL0;
    float3 OutA : TANGENT1;
    float3 OutB : BINORMAL1;
};

//What a fin's pixel shader is handed. Surface and Added are the screen's colour in PotatoFinLit (premultiplied, alpha in
//Surface.a, Added unused) and, in PotatoFinTextured, the surface's light in linear radiance: the part the stone's
//texture multiplies and the part it does not.
struct FinOutput
{
    float4 Position : POSITION0;
    float4 Surface : TEXCOORD0;
    //w the coverage: 1 on the edge, 0 at the fin's far side
    float4 Added : TEXCOORD1;
    //Where the stone's texture is read, and the normal it is blended by
    float3 WorldPosition : TEXCOORD2;
    float3 WorldNormal : TEXCOORD3;
};

//Everything a fin's two vertex shaders share: where the vertex goes, and the surface at this end of the edge
struct FinEdge
{
    float4 Position;
    float3 Here;
    float3 Normal;
    float3 SceneDiffuse;
    float3 SceneSpecular;
    float Coverage;
};

FinEdge PotatoFinEdge(FinInput input, InstanceInput instance)
{
    FinEdge edge;

    float4x4 world = float4x4(instance.WorldRow1, instance.WorldRow2, instance.WorldRow3, instance.WorldRow4);
    float3 here = mul(float4(input.Position.xyz, 1), world).xyz;
    float3 there = mul(float4(input.Other.xyz, 1), world).xyz;

    float3 toEye = EyePosition - here;
    float facingA = dot(NormalToWorld(input.FaceA, instance.WorldRow1.xyz, instance.WorldRow2.xyz, instance.WorldRow3.xyz), toEye);
    float facingB = dot(NormalToWorld(input.FaceB, instance.WorldRow1.xyz, instance.WorldRow2.xyz, instance.WorldRow3.xyz), toEye);

    //Directions of the mesh, carried as the positions are (not as normals: they lie IN their faces)
    float3 outA = mul(float4(input.OutA, 0), world).xyz;
    float3 outB = mul(float4(input.OutB, 0), world).xyz;

    //A concave crease is never an outline: it opens only with both faces showing, lies in the plane of the one facing
    //the eye MORE and carries the other's colour (EdgeFinMesh's remarks and Owner)
    bool concave = input.Other.w > 1.5;
    bool outline = !concave && facingA * facingB < 0;
    bool crease = input.Other.w > 0.5 && facingA > 0 && facingB > 0;
    bool ownerA = outline ? facingA > 0 : concave ? facingA < facingB : dot(toEye, outB) > 0;

    //Where the fin goes from the edge: out of the owner's face over its neighbour, or - concave - into the neighbour's
    //face along that face, which is the way out of the owner's reversed
    float3 outward = ownerA ? outA : outB;
    if (concave) outward = ownerA ? -outB : -outA;
    float3 shade = ownerA ? input.ShadeA : input.ShadeB;

    float4 clipHere = mul(mul(float4(here, 1), View), Projection);
    float4 clipThere = mul(mul(float4(there, 1), View), Projection);
    float4 clipOut = mul(mul(float4(outward, 0), View), Projection);

    //An edge with an end behind the eye has no place on the screen to stand a fin on
    float opened = (outline || crease) && clipHere.w > 1e-3 && clipThere.w > 1e-3 ? 1.0 : 0.0;

    //The edge on the screen, in pixels, and the direction across it - of the two, the one "outward" goes on the screen
    //(the derivative of xy / w along it, times w squared)
    float2 screenEdge = (clipThere.xy / max(clipThere.w, 1e-3) - clipHere.xy / max(clipHere.w, 1e-3)) * FinShape.xy;
    float2 across = float2(-screenEdge.y, screenEdge.x);
    across /= max(length(across), 1e-6);
    float2 screenOut = (clipOut.xy * clipHere.w - clipHere.xy * clipOut.w) * FinShape.xy;
    if (dot(across, screenOut) < 0) across = -across;

    float row = input.Position.w;
    edge.Position = clipHere;
    if (concave)
    {
        //Pushed along the neighbour's face, far enough that it stands the ramp's width from the edge ACROSS it on the
        //screen, at that face's own depth there: the depth is what the decal bias is given to work with. Never further
        //than a few times what the push would be straight along the face, for an edge seen nearly end-on
        float onScreen = length(screenOut);
        float along = max(abs(dot(screenOut, across)), 0.25 * onScreen);
        float step = row * FinShape.z * opened * clipHere.w * clipHere.w / max(along, 1e-4);
        //...and nothing at all for a face whose own direction barely moves on the screen (seen end-on): a step along
        //it would run off the screen
        step = onScreen < 1e-3 * clipHere.w * clipHere.w ? 0 : step;
        edge.Position += clipOut * step;
    }
    else
    {
        //Pushed out by the ramp's width, at the edge's own depth: pixels to clip space is over half the target and times w
        edge.Position.xy += across * (row * FinShape.z * opened * clipHere.w) / FinShape.xy;
    }

    //The surface at the edge, for both rows
    edge.Here = here;
    edge.Normal = NormalToWorld(shade, instance.WorldRow1.xyz, instance.WorldRow2.xyz, instance.WorldRow3.xyz);
    edge.Coverage = 1 - row;

    //The scene's own lamps, as PotatoVS takes them: on the side facing the eye for an open surface
    float3 normal = edge.Normal;
    float3 eye = normalize(toEye);
    if (TwoSidedNormals > 0 && dot(normal, eye) < 0) normal = -normal;

    edge.SceneDiffuse = 0;
    edge.SceneSpecular = 0;
    AddSceneLights(here, normal, eye, edge.SceneDiffuse, edge.SceneSpecular);

    return edge;
}

//A fin of a PotatoLit surface: LitPS at this end of the edge, done here
FinOutput PotatoFinLitVS(FinInput input, InstanceInput instance)
{
    FinEdge edge = PotatoFinEdge(input, instance);

    FinOutput output;
    output.Position = edge.Position;
    output.Surface = ToScreen(Shade(edge.Here, edge.Normal, instance.Custom, 1, edge.SceneDiffuse, edge.SceneSpecular, false));
    output.Added = float4(0, 0, 0, edge.Coverage);
    output.WorldPosition = edge.Here;
    output.WorldNormal = edge.Normal;

    return output;
}

//A fin of a PotatoTextured surface (opaque: a part with a detail texture is). Shade with the texture at 1 and at 0 is
//the surface's light with and without the part the texture multiplies, so their difference is that part.
FinOutput PotatoFinTexturedVS(FinInput input, InstanceInput instance)
{
    FinEdge edge = PotatoFinEdge(input, instance);

    Shaded whole = Shade(edge.Here, edge.Normal, instance.Custom, 1, edge.SceneDiffuse, edge.SceneSpecular, false);
    Shaded bare = Shade(edge.Here, edge.Normal, instance.Custom, 0, edge.SceneDiffuse, edge.SceneSpecular, false);

    FinOutput output;
    output.Position = edge.Position;
    output.Surface = float4(whole.Covered.rgb - bare.Covered.rgb, 1);
    output.Added = float4(bare.Covered.rgb + bare.Added, edge.Coverage);
    output.WorldPosition = edge.Here;
    output.WorldNormal = edge.Normal;

    return output;
}

//The whole premultiplied colour times the coverage
float4 FinLitPS(FinOutput input) : COLOR0
{
    return input.Surface * saturate(input.Added.w);
}

//TexturedPS with its light already worked out: the texture at this pixel, the curve, the coverage
float4 FinTexturedPS(FinOutput input) : COLOR0
{
    float3 detail = StoneDetail(input.WorldPosition, normalize(input.WorldNormal));

    return float4(ToDisplay(input.Surface.rgb * detail + input.Added.rgb), 1) * saturate(input.Added.w);
}

//BallCommon.fxh's Heartbeat and BallEmission: lub-dub, travelling along PulseDirection
float Heartbeat(float t)
{
    float phase = frac(t);
    float lubOffset = (phase - 0.10) * 13.0;
    float dubOffset = (phase - 0.29) * 15.0;

    return saturate(exp(-lubOffset * lubOffset) + 0.55 * exp(-dubOffset * dubOffset));
}

//A ghost's size (#794), carried in the dissolve channel below -1 (ModelInstance.GhostDissolve): the radius as a share of
//a whole ball's, 1 for anything else. The aim preview is the only ghost; it is drawn SMALLER rather than dithered, round
//the ball's own centre (the object position scaled before the world matrix takes it), which is what BallCommon.fxh's
//PatternVS does on the desktop. The owner saw this look on the Pi first (#789, where every dissolve was a size) and kept it
//for the ghost alone.
float GhostScale(float dissolve)
{
    return dissolve < -1.0 ? -dissolve - 1.0 : 1.0;
}

//A ball with no dither: the settled ones and the ghost. No clip(), which is what the Pi's frame stands on (#789): a pixel
//shader that can discard stops the GPU from rejecting a hidden pixel by depth before shading it, and on a cluster that is
//most of the balls it draws (measured: they are two thirds of a heavy level's frame, and the dissolve as a size and not a
//clip halved Girandole's). Every ball that IS dithered - a detached one, a colour cross-fade - goes in a draw of its own
//through PotatoBallDither below, which InstancedModelRenderer.DrawPotato splits off, so only those few pay for the clip.
VertexOutput PotatoBallVS(VertexInput input, InstanceInput instance)
{
    input.Position.xyz *= GhostScale(instance.Dissolve);

    VertexOutput output = PotatoVS(input, instance);

    //The heartbeat, here and not per pixel (#804): its phase turns by a tenth across a ball and its two exp were a
    //pixel's dearest instructions; between two vertices it is as good as straight
    output.DissolveRipple.z = Heartbeat(PulsePhase.w - dot(output.WorldPosition, PulsePhase.xyz));

    return output;
}

//BallCommon.fxh's DissolveNoise, verbatim: a hash with no sin in it, over cells of the screen
float DissolveNoise(float2 cell)
{
    float3 p = frac(cell.xyx * float3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yzx + 33.33);

    return frac((p.x + p.y) * p.z);
}

//What a ball's pixel is, in linear radiance: BallPS's whole body, a function because the rim's pixels (PotatoBallRim) are
//the same ball's and must come out of the same arithmetic, or the ring would show against the ball it finishes - and
//because a kind's figure (BallKindRadiance, #863) is painted on it before the display encode
float3 BallRadianceWith(VertexOutput input, float3 crust, float3 emissionStill, float3 emissionBeat)
{
    float3 normal = normalize(input.WorldNormal);

    //A ball is opaque, so its added light simply joins it
    Shaded parts = Shade(input.WorldPosition, normal, input.OcclusionData, crust, input.SceneDiffuse, input.SceneSpecular, true);
    float3 shaded = parts.Covered.rgb + parts.Added;
    float occlusion = parts.Occlusion;
    float beat = input.DissolveRipple.z;

    //BallCommon.fxh's BallEmission and, for the lava (#795), BallLava.fxh's seams as their average: the resting glow
    //occluded squared and the seams' linearly, the beat's own share of each riding through. See the uniforms for what
    //each of the four is; a style with no glow has zeros in two of them.
    shaded += (emissionStill * occlusion + BallGlowStill) * occlusion + (emissionBeat + BallGlowBeat * occlusion) * beat;

    //The ripple through the cluster (#331): a flash towards the ball's own hue, or the ceiling's alarm red
    float ripple = input.DissolveRipple.y;
    float amount = abs(ripple);
    float3 lit = shaded + BallFlash * amount;
    float3 alarmed = lerp(shaded, BallAlarm.rgb, amount * BallAlarm.a);
    shaded = ripple < 0 ? alarmed : lit;

    return shaded;
}

//The plain ball: its crust and its glow as the draw's uniforms say
float3 BallRadiance(VertexOutput input)
{
    return BallRadianceWith(input, BallCrust, BallEmissionStill, BallEmissionBeat);
}

//The same, display-encoded
float3 BallColour(VertexOutput input)
{
    return ToDisplay(BallRadiance(input));
}

float4 BallPS(VertexOutput input) : COLOR0
{
    return float4(BallColour(input), 1);
}

//Testing only (#804): a ball as its flat colour, no light at all. Drawn in place of BallPS (InstancedModelRenderer.
//PotatoFlatBalls, the Game's "ballflat"), it is the floor under any cheaper ball shader: what the frame costs when a
//ball's pixel costs nothing.
float4 BallFlatPS(VertexOutput input) : COLOR0
{
    return float4(BallCrust, 1);
}

//THE BALL'S RIM (#804): the anti-aliasing of a ball's outline, without a multisampled target and without a full-screen
//pass. A ball is a sphere, so where its outline is, is a formula: after every opaque thing is in the target, one thin ring
//is drawn over each ball's outline, blended, depth-TESTED and not depth-written, whose alpha falls from 1 on the outline to
//0 one pixel outside it. That is exact coverage of the pixel by the ball (a box filter over a straight edge), blended
//against what is really behind it - which a hard-edged mesh cannot have, having already replaced it. ("Discontinuity
//edge overdraw", Sander, Hoppe, Snyder and Gortler 2001, with no silhouette to search for.) The ball grows by half a pixel.
//
//THE GEOMETRY. From an eye at distance d a sphere of radius R shows the circle where the eye's rays touch it: nearer than
//the centre by R*R/d and smaller, R*sqrt(1 - (R/d)^2), in the plane across the line of sight. The strip is two rows of
//vertices on that plane: one a pixel and the mesh's own shortfall INSIDE the limb, one the ramp's width OUTSIDE it. Every
//point of it lies at the limb's own depth, which is what makes the depth test right with no bias at all: just inside its
//outline a ball's own surface is much nearer than its limb (a pixel inside, by 0.4 of the radius for a ball 12 pixels in
//radius), so the ring is hidden behind its own ball wherever the mesh covers, and shows in the slivers an inscribed LOD
//mesh leaves short of the true circle (filling them: the outline becomes a circle whatever the mesh) and outside; and a
//neighbour's surface is in front of this ball's limb exactly where that neighbour really is in front of it.
//
//THE ALPHA is measured per pixel, not interpolated: the strip carries its place on the limb's plane in units of the limb's
//radius, the pixel shader takes that vector's length, and the ramp is a true circle whatever the strip's segment count.
//
//THE COLOUR is BallColour's, at the normal the sphere has there: its own inside the limb, and at and beyond it the one
//half a pixel inside - what the part of the ball in a partly covered pixel looks like, not the limb's own grazing normal,
//where the Fresnel term is at its peak and a ring shaded so would be an outline drawn round the ball.
//
//A ball being dithered has no ring (its outline is not an edge) and neither has one stretched off round (the shot's
//smear): both collapse the strip to a point, here, so the instance stream is the ball draw's own, as uploaded.
struct RimVertexOutput
{
    float4 Position : POSITION0;
    float3 WorldPosition : TEXCOORD0;
    float3 WorldNormal : TEXCOORD1;
    float4 OcclusionData : TEXCOORD2;
    float3 DissolveRipple : TEXCOORD3;
    float3 SceneDiffuse : TEXCOORD4;
    float3 SceneSpecular : TEXCOORD5;
    //xy: the place on the limb's plane, in limb radii (1 is the outline). z: the limb's radius in pixels
    float3 Rim : TEXCOORD6;
};

//corner.xy is a point of the unit circle, corner.z the row: 0 inside the limb, 1 outside it
RimVertexOutput PotatoBallRimVS(float4 corner : POSITION0, InstanceInput instance)
{
    RimVertexOutput output;

    float3 centre = instance.WorldRow4.xyz;
    float3 axes = float3(dot(instance.WorldRow1.xyz, instance.WorldRow1.xyz),
        dot(instance.WorldRow2.xyz, instance.WorldRow2.xyz), dot(instance.WorldRow3.xyz, instance.WorldRow3.xyz));
    float dissolve = instance.Dissolve;

    //1 for a ball that has a ring: round, and whole or a ghost (below -1, a size and not a cut)
    float ringed = step(abs(axes.x - axes.y) + abs(axes.x - axes.z), 0.02 * axes.x)
        * (dissolve == 0 || dissolve < -1.0 ? 1.0 : 0.0);

    float radius = RimShape.y * sqrt(axes.x) * GhostScale(dissolve);

    float3 toEye = EyePosition - centre;
    float eyeDistance = max(length(toEye), 1e-4);
    float3 view = toEye / eyeDistance;
    float sine = min(radius / eyeDistance, 0.98);
    float3 limbCentre = centre + view * (radius * sine);
    float limbRadius = radius * sqrt(1 - sine * sine);

    //Any two directions across the line of sight: which is which only turns the ring about its own centre
    float3 across = normalize(cross(view, abs(view.y) < 0.99 ? float3(0, 1, 0) : float3(1, 0, 0)));
    float3 along = cross(view, across);
    float3 radial = corner.x * across + corner.y * along;

    float pixel = mul(mul(float4(limbCentre, 1), View), Projection).w * RimShape.x;
    float limbPixels = limbRadius / max(pixel, 1e-6);

    float reachPixels = corner.z > 0.5
        ? (limbPixels + RimShape.w) * RimSecant
        : max(limbPixels * (1 - RimShape.z) - 1.0, 0);
    float reach = reachPixels / max(limbPixels, 1e-4) * ringed;

    float3 ringPosition = limbCentre + radial * (limbRadius * reach);
    output.Position = mul(mul(float4(ringPosition, 1), View), Projection);
    output.Rim = float3(corner.xy * reach, limbPixels);

    //The sphere's normal half a pixel inside its limb, on this radius (see THE COLOUR), and the point of the sphere
    //that has it. The same for both rows: the strip shows only where its own ball's mesh does not, which is at the
    //limb and beyond it, and a normal that turned across the strip would dim the ring towards its inner row - a dark
    //line between the ball's own bright last pixel and the ring (seen, in the first cut).
    float inside = 1 - 0.5 / max(limbPixels, 1.0);
    float3 normal = radial * inside + view * sqrt(saturate(1 - inside * inside));

    output.WorldNormal = normal;
    output.WorldPosition = centre + normal * radius;
    output.OcclusionData = instance.Custom;
    output.DissolveRipple = float3(dissolve, instance.Ripple,
        Heartbeat(PulsePhase.w - dot(output.WorldPosition, PulsePhase.xyz)));

    output.SceneDiffuse = 0;
    output.SceneSpecular = 0;
    AddSceneLights(output.WorldPosition, normal, normalize(EyePosition - output.WorldPosition), output.SceneDiffuse,
        output.SceneSpecular);

    return output;
}

//Premultiplied, for BlendState.AlphaBlend. The coverage is 1 everywhere inside the outline (the slivers a coarse mesh
//leaves) and falls to nothing across the ramp outside it.
float4 BallRimPS(RimVertexOutput input) : COLOR0
{
    VertexOutput ball;
    ball.Position = 0;
    ball.WorldPosition = input.WorldPosition;
    ball.WorldNormal = input.WorldNormal;
    ball.OcclusionData = input.OcclusionData;
    ball.DissolveRipple = input.DissolveRipple;
    ball.SceneDiffuse = input.SceneDiffuse;
    ball.SceneSpecular = input.SceneSpecular;

    float coverage = saturate(1 - (length(input.Rim.xy) - 1) * input.Rim.z / RimShape.w);

    return float4(BallColour(ball) * coverage, coverage);
}

technique PotatoLit
{
    pass P0
    {
        VertexShader = compile POTATO_VS PotatoVS();
        PixelShader = compile POTATO_PS LitPS();
    }
};

technique PotatoTextured
{
    pass P0
    {
        VertexShader = compile POTATO_VS PotatoVS();
        PixelShader = compile POTATO_PS TexturedPS();
    }
};

technique PotatoBall
{
    pass P0
    {
        VertexShader = compile POTATO_VS PotatoBallVS();
        PixelShader = compile POTATO_PS BallPS();
    }
};

//The dithered balls (#794): the desktop's dissolve, pixel for pixel - a ball going (+d) keeps the pixels whose noise is
//above d, one arriving (-d) those below |d|, so the two draws of a cross-fade partition the ball exactly. The cell is a
//block of the SCREEN, snapped with floor so every sample in it takes the same decision; VPOS is the pixel's position in
//the back buffer, which is what SV_POSITION is in a Shader Model 4 pixel shader - and there it is the only spelling:
//the DirectX build (#808) reads the position it was handed, as the desktop's own dissolve does, where OpenGL's Shader
//Model 3 may not read a position in a pixel shader at all. Drawn whole-sized (the vertex shader scales only a ghost,
//and a ghost is never in this draw).
#if OPENGL
float4 BallDitherPS(VertexOutput input, float2 vpos : VPOS) : COLOR0
{
#else
float4 BallDitherPS(VertexOutput input) : COLOR0
{
    float2 vpos = input.Position.xy;
#endif
    float noise = DissolveNoise(floor(vpos / DissolvePixelSize));
    float dissolve = input.DissolveRipple.x;

    clip(dissolve >= 0 ? noise - dissolve : -dissolve - noise);

    return BallPS(input);
}

technique PotatoBallDither
{
    pass P0
    {
        VertexShader = compile POTATO_VS PotatoBallVS();
        PixelShader = compile POTATO_PS BallDitherPS();
    }
};

//A KIND'S FIGURE (#863): the ball's radiance with its kind's figure painted on before the display encode, for the three
//kinds whose desktop look is a figure on the ball - the acid, the sick ball, the gravity well (the Cutter's saw face is a
//program of its own, PotatoBallCutter, #766). A
//program of its own, so the ordinary ball's is untouched instruction for instruction (V3D_DEBUG=shaderdb): the kinds that
//draw it are a handful of balls in a level. Which figure is a uniform, so the branches are static for the draw.
float3 BallKindRadiance(VertexOutput input)
{
    float3 shaded = BallRadiance(input);
    float3 normal = normalize(input.WorldNormal);
    float beat = input.DissolveRipple.z;

    [branch]
    if (KindFigure.x < 1.5)
    {
        //The acid's lower half full of glowing liquid (BallAcid.fxh, #627): the waterline at KindFigure.y of the ball's
        //height (a sphere's normal IS the point's height on it), a foam line along it, the pool brightest at the bottom
        //and swelling with the beat
        float depth = KindFigure.y - normal.y;
        float fill = smoothstep(-0.06, 0.06, depth);
        float foam = 1 - smoothstep(0, 0.08, abs(depth));
        float3 pool = KindGlow * (KindFigure.z * (0.7 + 0.3 * saturate(depth * 1.5)) * (0.8 + 0.3 * beat));
        shaded = lerp(shaded, pool, fill) + KindGlow * (foam * KindFigure.w);
    }
    else if (KindFigure.x < 2.5)
    {
        //The sick ball's one crust (BallInfectious.fxh, #629): the side of the ball that faces KindAxis, the player's
        //side, with a ragged wet rim, in the crust's olive with the spores' glow riding the beat
        float side = dot(normal, KindAxis);
        float ragged = sin(normal.x * 17.0 + normal.z * 9.0) * sin(normal.y * 13.0 - normal.x * 7.0);
        float crust = smoothstep(KindFigure.y - 0.12, KindFigure.y + 0.12, side + ragged * KindFigure.w);
        shaded = lerp(shaded, KindGlow * (KindFigure.z * (0.75 + 0.35 * beat)), crust);
    }
    else
    {
        //The gravity well (BallGravity.fxh, #630): a dark eye facing the eye, the whirl's bright ring round it, the
        //limb darkened - the ball pulled into its own centre
        float3 eye = normalize(EyePosition - input.WorldPosition);
        float facing = saturate(dot(normal, eye));
        float well = smoothstep(KindFigure.y - 0.08, KindFigure.y + 0.08, facing);
        float ring = smoothstep(KindFigure.y - 0.25, KindFigure.y - 0.08, facing) * (1 - well);
        float limb = 1 - smoothstep(0.1, 0.45, facing);
        shaded = shaded * ((1 - KindFigure.z * well) * (1 - 0.5 * limb)) + KindGlow * (ring * KindFigure.w);
    }

    return shaded;
}

float4 BallKindPS(VertexOutput input) : COLOR0
{
    return float4(ToDisplay(BallKindRadiance(input)), 1);
}

//The dithered kind (#794): BallDitherPS's clip, then the figure
#if OPENGL
float4 BallKindDitherPS(VertexOutput input, float2 vpos : VPOS) : COLOR0
{
#else
float4 BallKindDitherPS(VertexOutput input) : COLOR0
{
    float2 vpos = input.Position.xy;
#endif
    float noise = DissolveNoise(floor(vpos / DissolvePixelSize));
    float dissolve = input.DissolveRipple.x;

    clip(dissolve >= 0 ? noise - dissolve : -dissolve - noise);

    return BallKindPS(input);
}

technique PotatoBallKind
{
    pass P0
    {
        VertexShader = compile POTATO_VS PotatoBallVS();
        PixelShader = compile POTATO_PS BallKindPS();
    }
};

technique PotatoBallKindDither
{
    pass P0
    {
        VertexShader = compile POTATO_VS PotatoBallVS();
        PixelShader = compile POTATO_PS BallKindDitherPS();
    }
};

//===================================================================================================
//THE COLOUR CUE (#737) ON THE POTATO PATH (#828): BallColourCue.fxh's figures, function for function, read from the
//four uniforms the desktop's programs read the figure from (BallColourCueTechniques.fxh; InstancedModelRenderer sets
//them by name) and painted on the ball as the ink the figure covers this pixel with. The inks are the desktop's too
//(Prazsky.BS3D.ColourCues: the plain colour in two shades that average to it), but folded on the CPU into what this
//effect's ball program takes (#804): the crust and the resting and beating glow in the figure's ink and in the
//ground's, lerped per pixel by the figure's coverage. One program for every style, the styles' bodies being one
//here, chosen by DrawPotato for a draw whose paint is not empty, so the plain ball's program is untouched. The
//figure is in object space (every ball of a colour carries the same one, and it turns with its ball), from
//PotatoBallCueVS. ⚠ The functions between the two rules below are BallColourCue.fxh's: a figure changed there is
//changed here (and in ColourCueField.cs) in the same commit.
//===================================================================================================
float4 ColourCueA;
float4 ColourCueB;
float4 ColourCueC;
float4x4 ColourCueFrame;
float3 CueCrustFigure;
float3 CueCrustGround;
float3 CueEmissionStillFigure;
float3 CueEmissionStillGround;
float3 CueEmissionBeatFigure;
float3 CueEmissionBeatGround;

struct ColourCuePaint
{
    float4 a;
    float4 b;
    float4 c;
    float3x3 frame;
};

//BallCommon.fxh's AntialiasedStep: a one-pixel soft edge on a field
float AntialiasedStep(float edge, float value)
{
    float width = max(fwidth(value), 1e-5);

    return smoothstep(edge - width, edge + width, value);
}

//---- BallColourCue.fxh, verbatim from here ----
//The regular solids' vertices, as axes (both ends of each are a vertex) except the tetrahedron's, which has no
//opposite vertices: the most even ways to put 4, 8, 12 and 20 points on a ball. Six is the frame's own axes.
static const float3 ColourCueTetrahedron[4] =
{
    float3(0.577350, 0.577350, 0.577350),
    float3(0.577350, -0.577350, -0.577350),
    float3(-0.577350, 0.577350, -0.577350),
    float3(-0.577350, -0.577350, 0.577350)
};

static const float3 ColourCueCube[4] =
{
    float3(0.577350, 0.577350, 0.577350),
    float3(0.577350, 0.577350, -0.577350),
    float3(0.577350, -0.577350, 0.577350),
    float3(-0.577350, 0.577350, 0.577350)
};

static const float3 ColourCueIcosahedron[6] =
{
    float3(0.000000, 0.525731, 0.850651),
    float3(0.000000, 0.525731, -0.850651),
    float3(0.525731, 0.850651, 0.000000),
    float3(0.525731, -0.850651, 0.000000),
    float3(0.850651, 0.000000, 0.525731),
    float3(-0.850651, 0.000000, 0.525731)
};

static const float3 ColourCueDodecahedron[10] =
{
    float3(0.577350, 0.577350, 0.577350),
    float3(0.577350, 0.577350, -0.577350),
    float3(0.577350, -0.577350, 0.577350),
    float3(-0.577350, 0.577350, 0.577350),
    float3(0.000000, 0.356822, 0.934172),
    float3(0.000000, 0.356822, -0.934172),
    float3(0.356822, 0.934172, 0.000000),
    float3(0.356822, -0.934172, 0.000000),
    float3(0.934172, 0.000000, 0.356822),
    float3(-0.934172, 0.000000, 0.356822)
};

//Below about seven target pixels of radius a figure cannot be drawn, only aliased, so it is eased out on the
//pixel footprint (the vinyl's yardstick, surface per pixel over the radius): whole up to 0.2, gone by 0.4. A
//ball in play is 0.07-0.15 at the desktop's and the laptop's resolutions, so this is the overview's far balls
//and nothing a player aims at.
static const float ColourCueFadeStart = 2.0;
static const float ColourCueFadeRate = 5.0;

//The cosine of the angle to the nearest vertex of a solid, `solid` its vertex count (-4 the tetrahedron turned
//inside out, the other four corners of a cube). On a per-draw uniform, so the branches cannot diverge.
float ColourCueNearest(float3 q, float solid)
{
    float nearest = -1;

    [branch]
    if (solid < -3.5)
    {
        [unroll]
        for (int i = 0; i < 4; i++) nearest = max(nearest, -dot(q, ColourCueTetrahedron[i]));
    }
    else if (solid < 4.5)
    {
        [unroll]
        for (int i = 0; i < 4; i++) nearest = max(nearest, dot(q, ColourCueTetrahedron[i]));
    }
    else if (solid < 6.5)
    {
        float3 m = abs(q);
        nearest = max(m.x, max(m.y, m.z));
    }
    else if (solid < 8.5)
    {
        [unroll]
        for (int i = 0; i < 4; i++) nearest = max(nearest, abs(dot(q, ColourCueCube[i])));
    }
    else if (solid < 12.5)
    {
        [unroll]
        for (int i = 0; i < 6; i++) nearest = max(nearest, abs(dot(q, ColourCueIcosahedron[i])));
    }
    else
    {
        [unroll]
        for (int i = 0; i < 10; i++) nearest = max(nearest, abs(dot(q, ColourCueDodecahedron[i])));
    }

    return nearest;
}

//One family of bands round an axis: `along` the height along it, `around` the angle round it. Every count of
//waves and dashes is a whole number, so sin and cos of it stay continuous across atan2's cut.
float ColourCueBandFamily(float along, float around, float4 a, float4 b, float4 c)
{
    float t = a.y * along + a.z + b.x * sin(b.y * around);
    float wave = cos(3.14159265 * t);
    float field = wave - cos(3.14159265 * a.w);

    //A hollow band is its two edges: a double line
    if (b.z > 0) field = min(field, cos(3.14159265 * b.z) - wave);

    //A dashed one is cut round the ball
    if (b.w > 0) field = min(field, cos(b.w * around) - cos(3.14159265 * c.x));

    return field;
}

//A heart, point down: a square stood on its corner with a disc on each upper side, as a heart is drawn by hand
float ColourCueHeart(float2 p)
{
    p.y -= 0.08;
    float corner = (0.672 - (abs(p.x) + abs(p.y + 0.15))) * 0.707107;
    float lobe = 0.475 - length(float2(abs(p.x), p.y) - float2(0.336, 0.186));

    return max(corner, lobe);
}

//A spade's or a club's stem: a short foot widening downwards
float ColourCueStem(float2 p)
{
    return min(0.06 + 0.25 * (-0.30 - p.y) - abs(p.x), min(p.y + 0.90, -0.20 - p.y));
}

//The emblems' signed fields, in the face's units over the emblem's size, positive inside. Each is the plain
//distance algebra of its shape (discs, half-planes, a polar star), sized to fill about the same share of its
//face, so that an emblem is told by its outline, not by how much of the ball it inks. The numbers are the shapes'.
float ColourCueEmblem(float2 p, float shape)
{
    float field;

    [branch]
    if (shape < 1.5)
    {
        //1 a five-pointed star, a point up. 1 along a point and 0 in the notch between two, squared so the arms
        //taper like a star's and do not bulge; five points, so the period also hides atan2's cut
        float spoke = abs(frac((atan2(p.y, p.x) - 1.5707963) * (5.0 / 6.2831853)) * 2 - 1);
        field = lerp(0.44, 1.08, spoke * spoke) - length(p);
    }
    else if (shape < 2.5)
    {
        //2 a heart
        field = ColourCueHeart(p);
    }
    else if (shape < 3.5)
    {
        //3 a spade: a heart upside down on a stem
        field = max(ColourCueHeart(float2(p.x, 0.15 - p.y) * 1.2), ColourCueStem(p));
    }
    else if (shape < 4.5)
    {
        //4 a club: three discs and a heart between them, on a stem
        float leaves = max(0.34 - length(p - float2(0, 0.40)),
            max(0.34 - length(p - float2(0.40, -0.08)), 0.34 - length(p - float2(-0.40, -0.08))));
        field = max(max(leaves, 0.20 - length(p - float2(0, 0.08))), ColourCueStem(p));
    }
    else if (shape < 5.5)
    {
        //5 a diamond, the card's lozenge
        field = 1 - (abs(p.x) / 0.66 + abs(p.y));
    }
    else if (shape < 6.5)
    {
        //6 a square
        field = 0.62 - max(abs(p.x), abs(p.y));
    }
    else if (shape < 7.5)
    {
        //7 a ring: one, never two in one another (two concentric are the gravity well's bullseye)
        float d = length(p);
        field = min(0.85 - d, d - 0.50);
    }
    else if (shape < 8.5)
    {
        //8 a triangle, point up
        field = min(0.45 - (abs(p.x) * 0.866025 + p.y * 0.5), p.y + 0.45);
    }
    else if (shape < 9.5)
    {
        //9 a crescent moon: a disc with a disc taken out of it
        field = min(0.85 - length(p), length(p - float2(0.42, 0.18)) - 0.68);
    }
    else if (shape < 10.5)
    {
        //10 a drop: a disc drawn up to a point by the two lines from the point that touch it
        field = max(0.55 - length(p - float2(0, -0.25)),
            min(-(abs(p.x) * 0.888 + (p.y - 0.95) * 0.458), p.y + 0.25));
    }
    else if (shape < 11.5)
    {
        //11 a flower: four petals round a heart
        float petals = max(max(0.40 - length(p - float2(0.42, 0)), 0.40 - length(p + float2(0.42, 0))),
            max(0.40 - length(p - float2(0, 0.42)), 0.40 - length(p + float2(0, 0.42))));
        field = max(petals, 0.30 - length(p));
    }
    else if (shape < 12.5)
    {
        //12 a chevron pointing up
        field = min(0.28 - abs(p.y - 0.35 + abs(p.x) * 0.9), 0.85 - abs(p.x));
    }
    else if (shape < 13.5)
    {
        //13 a saltire, an X. Square to the face it would be a "+", the bomb's two seams seen face on
        float2 r = float2(p.x + p.y, p.x - p.y) * 0.707107;
        field = max(min(0.24 - abs(r.x), 0.95 - abs(r.y)), min(0.24 - abs(r.y), 0.95 - abs(r.x)));
    }
    else
    {
        //14 a hexagon
        float2 m = abs(p);
        field = 0.75 - max(m.x * 0.866025 + m.y * 0.5, m.y);
    }

    return field;
}

//The figure's signed field, positive inside it. No derivative inside the branches - they are on a per-draw
//uniform and cannot diverge, but the antialiasing that needs the field's screen gradient is taken outside them.
float ColourCueMotifField(float3 direction, ColourCuePaint cue)
{
    float3 q = mul(cue.frame, direction);
    float field;

    [branch]
    if (cue.a.x < 1.5)
    {
        field = ColourCueBandFamily(q.y, atan2(q.z, q.x), cue.a, cue.b, cue.c);
    }
    else if (cue.a.x < 2.5)
    {
        float nearest = ColourCueNearest(q, cue.a.y);

        //A spot, or a ring where an inner radius is given (its cosine is 2, out of reach, where none is)
        field = min(nearest - cue.a.z, cue.a.w - nearest);

        //A second solid's spots, the other size of a two-size pattern
        [branch]
        if (cue.b.x != 0) field = max(field, ColourCueNearest(q, cue.b.x) - cue.b.y);
    }
    else if (cue.a.x < 3.5)
    {
        float3 cell = q * cue.a.y;
        field = sin(cell.x) * sin(cell.y) * sin(cell.z);
    }
    else
    {
        //The face of the frame's cube this direction is on, and where on it (a gnomonic projection): a select, not
        //a branch, so the quad stays together. On the four side faces the emblem stands up along the frame's Y.
        float3 m = abs(q);
        float2 uv = m.x >= max(m.y, m.z) ? float2(q.z, q.y) / m.x
            : (m.y >= m.z ? float2(q.x, q.z) / m.y : float2(q.x, q.y) / m.z);

        field = ColourCueEmblem(uv / cue.a.z, cue.a.y);
    }

    return field;
}

//How much of this pixel the painted figure covers, 0..1: a one-pixel soft edge, and on a ball too small to carry
//the figure, the figure's own share of the ball (cue.c.w), so that the two inks mix to the ball's plain colour.
//
//An emblem's field JUMPS where two faces of its cube meet, each face having its own projection, and the soft edge's
//width, taken over the pixel quad, would span the jump: a faint line of ink (up to a third of the figure's) along
//parts of the cube's edges, away from any emblem (the chevron, drop, triangle, star, spade, club and diamond leave
//one). No emblem reaches the edge of its face, so a quad that straddles two faces is outside every emblem and draws
//the ground. The face is the field's own select, taken here because a derivative may not sit in its branches.
float ColourCueMotif(float3 direction, float footprint, ColourCuePaint cue)
{
    float field = ColourCueMotifField(direction, cue);
    float fade = saturate(ColourCueFadeStart - footprint * ColourCueFadeRate);
    float figure = AntialiasedStep(0, field);

    float3 m = abs(mul(cue.frame, direction));
    float face = m.x >= max(m.y, m.z) ? 0 : (m.y >= m.z ? 1 : 2);
    figure = cue.a.x > 3.5 && fwidth(face) > 0 ? 0 : figure;

    return lerp(cue.c.w, figure, fade);
}

//---- to here ----

struct CueVertexOutput
{
    float4 Position : POSITION0;
    float3 WorldPosition : TEXCOORD0;
    float3 WorldNormal : TEXCOORD1;
    float4 OcclusionData : TEXCOORD2;
    float3 DissolveRipple : TEXCOORD3;
    float3 SceneDiffuse : TEXCOORD4;
    float3 SceneSpecular : TEXCOORD5;
    //The direction from the ball's centre in the ball's own space: where on the ball this is, whatever way it turns
    float3 ObjectDirection : TEXCOORD6;
};

CueVertexOutput PotatoBallCueVS(VertexInput input, InstanceInput instance)
{
    VertexOutput ball = PotatoBallVS(input, instance);

    CueVertexOutput output;
    output.Position = ball.Position;
    output.WorldPosition = ball.WorldPosition;
    output.WorldNormal = ball.WorldNormal;
    output.OcclusionData = ball.OcclusionData;
    output.DissolveRipple = ball.DissolveRipple;
    output.SceneDiffuse = ball.SceneDiffuse;
    output.SceneSpecular = ball.SceneSpecular;
    output.ObjectDirection = normalize(input.Position.xyz);

    return output;
}

//The ball with its colour's figure on it: the figure's coverage of this pixel, then the crust and the glow in the
//ink it covers it with. The footprint is the desktop's (BallVinyl.fxh: the surface a pixel spans over the radius),
//taken on the object direction, which is the position over the radius.
//
//FOUR PROGRAMS, ONE PER KIND OF FIGURE, the kind a literal: with the kind a uniform, one program carried every
//kind's branch and V3D sized its registers for the dearest (969 instructions, 58 temporaries, +2.9 ms on Girandole
//at native); with the kind folded at compile time each program is its own figure's arithmetic and nothing else.
//DrawPotato picks the program by the paint's kind.
float4 BallCue(CueVertexOutput input, float kind)
{
    VertexOutput ball;
    ball.Position = input.Position;
    ball.WorldPosition = input.WorldPosition;
    ball.WorldNormal = input.WorldNormal;
    ball.OcclusionData = input.OcclusionData;
    ball.DissolveRipple = input.DissolveRipple;
    ball.SceneDiffuse = input.SceneDiffuse;
    ball.SceneSpecular = input.SceneSpecular;

    ColourCuePaint cue;
    cue.a = float4(kind, ColourCueA.yzw);
    cue.b = ColourCueB;
    cue.c = ColourCueC;
    cue.frame = (float3x3)ColourCueFrame;

    float3 direction = normalize(input.ObjectDirection);
    float footprint = length(ddx(direction)) + length(ddy(direction));
    float figure = ColourCueMotif(direction, footprint, cue);

    float3 shaded = BallRadianceWith(ball,
        lerp(CueCrustGround, CueCrustFigure, figure),
        lerp(CueEmissionStillGround, CueEmissionStillFigure, figure),
        lerp(CueEmissionBeatGround, CueEmissionBeatFigure, figure));

    return float4(ToDisplay(shaded), 1);
}

float4 BallCueBandsPS(CueVertexOutput input) : COLOR0
{
    return BallCue(input, 1);
}

float4 BallCueSpotsPS(CueVertexOutput input) : COLOR0
{
    return BallCue(input, 2);
}

float4 BallCueChecksPS(CueVertexOutput input) : COLOR0
{
    return BallCue(input, 3);
}

float4 BallCueEmblemsPS(CueVertexOutput input) : COLOR0
{
    return BallCue(input, 4);
}

technique PotatoBallCueBands
{
    pass P0
    {
        VertexShader = compile POTATO_VS PotatoBallCueVS();
        PixelShader = compile POTATO_PS BallCueBandsPS();
    }
};

technique PotatoBallCueSpots
{
    pass P0
    {
        VertexShader = compile POTATO_VS PotatoBallCueVS();
        PixelShader = compile POTATO_PS BallCueSpotsPS();
    }
};

technique PotatoBallCueChecks
{
    pass P0
    {
        VertexShader = compile POTATO_VS PotatoBallCueVS();
        PixelShader = compile POTATO_PS BallCueChecksPS();
    }
};

technique PotatoBallCueEmblems
{
    pass P0
    {
        VertexShader = compile POTATO_VS PotatoBallCueVS();
        PixelShader = compile POTATO_PS BallCueEmblemsPS();
    }
};

//THE CUTTER'S SAW FACE (#766; the owner on Potato, 2026-10-17: "bring it a bit closer to the desktop look"). The desktop
//paints the face of the saw on the ball (BallCutter.fxh): a ring of sixteen hooked teeth glowing white-hot and cooling to
//amber at their base, round a hub - a groove, a brighter washer, three bolts a little off their thirds and the arbor's
//dark hole - and a lit slit round the outline where the blade goes in. This is that figure cut down to Shader Model 3:
//the same polar and azimuthal layout and the same figures, the edges smoothed over the pixel's own footprint (as the
//cue's are) instead of the desktop's band-limiting; no lathe rings, no nicks and no relief, which a Potato ball has none
//of. On the instance's own frame (the object direction), so the teeth and the bolts turn with the saw, which is what
//shows it spinning. A program of its own, so neither the ordinary ball's program nor the other kinds' (PotatoBallKind,
//whose registers V3D sizes for the dearest branch) pays a cycle for it: at most two rounds in a frame draw it.
//KindFigure: x the teeth's glow, y the slit's, z how much brighter the washer is; KindGlow the accent, linear.
static const float SawTeeth = 16.0;
static const float SawInner = 0.50;
static const float SawGullet = 0.60;
static const float SawTip = 0.76;
static const float SawHub = 0.30;
static const float SawGroove = 0.02;
static const float SawBoltPolar = 0.17;
static const float SawBoltRadius = 0.055;
static const float SawArbor = 0.05;
static const float SawSlit = 0.06;
static const float3 SawEmber = float3(1.0, 0.55, 0.22);

float3 CutterFaceRadiance(CueVertexOutput input)
{
    VertexOutput ball;
    ball.Position = input.Position;
    ball.WorldPosition = input.WorldPosition;
    ball.WorldNormal = input.WorldNormal;
    ball.OcclusionData = input.OcclusionData;
    ball.DissolveRipple = input.DissolveRipple;
    ball.SceneDiffuse = input.SceneDiffuse;
    ball.SceneSpecular = input.SceneSpecular;

    float3 direction = normalize(input.ObjectDirection);
    float footprint = max(length(ddx(direction)) + length(ddy(direction)), 1e-4);

    //Polar angle from the nearer pole - the face the lens looks at - and the angle round it
    float polar = acos(saturate(abs(direction.y)));
    float azimuth = atan2(direction.z, direction.x);

    //The hub: the groove, the washer inside it, the arbor's hole and the three bolts
    float groove = 1 - smoothstep(SawGroove, SawGroove + footprint, abs(polar - SawHub));
    float washer = 1 - smoothstep(SawHub - footprint, SawHub + footprint, polar);
    float arbor = 1 - smoothstep(SawArbor - footprint, SawArbor + footprint, polar);

    float side = direction.y < 0 ? -1.0 : 1.0;
    float bolt = 0;
    [unroll]
    for (int i = 0; i < 3; i++)
    {
        float place = 2.0943951 * i + 0.17 * sin(4.1 * i + 1.3) + (side < 0 ? 1.0472 : 0.0);
        float3 boltAt = float3(sin(SawBoltPolar) * cos(place), cos(SawBoltPolar) * side, sin(SawBoltPolar) * sin(place));
        float d = length(direction - boltAt);
        bolt = max(bolt, 1 - smoothstep(SawBoltRadius - footprint, SawBoltRadius + footprint, d));
    }

    //The teeth: which tooth, how far through its pitch, and the outline there - a long back rising to the tip and a short
    //face falling, two of the sixteen chipped short (#640); under a pixel a tooth is noise, so the outline settles on its
    //mean as the ball recedes and the ring stays a ring
    float phase = azimuth / 6.2831853 * SawTeeth + SawTeeth;
    float through = frac(phase);
    float tooth = fmod(floor(phase), SawTeeth) + (side < 0 ? 7.0 : 0.0);
    float height = (tooth == 5.0 || tooth == 12.0) ? 0.35 : 0.82 + 0.18 * frac(tooth * 0.618034);
    float profile = through < 0.75 ? through / 0.75 : (1 - through) / 0.25;
    profile = lerp(0.5, profile * height, saturate(2.0 - footprint * SawTeeth * 0.35));
    float outline = SawGullet + (SawTip - SawGullet) * profile;
    float saw = (1 - smoothstep(outline - footprint, outline + footprint, polar))
        * smoothstep(SawInner - footprint, SawInner + footprint, polar);
    float sawHot = saturate((polar - SawInner) / (outline - SawInner));

    //The steel, the washer brighter, the groove and the arbor darker, a bolt head brighter still
    float3 shaded = BallRadiance(ball) * ((1 + KindFigure.z * washer) * (1 - 0.7 * groove) * (1 - 0.8 * arbor) * (1 + 0.6 * bolt));

    //THE LIGHT: the accent, white at the teeth's tips and amber at their base, in the teeth and in the slit round the outline
    float3 accent = KindGlow;
    float3 sawLight = lerp(accent * SawEmber, accent, saturate(sawHot * 1.4)) * (KindFigure.x * lerp(0.45, 1.0, sawHot));
    float slit = 1 - smoothstep(SawSlit - footprint, SawSlit + footprint, abs(direction.y));
    float3 hot = lerp(accent * SawEmber, accent, 0.55);

    shaded = lerp(shaded, hot * KindFigure.y, slit);
    return lerp(shaded, sawLight, saw);
}

float4 BallCutterPS(CueVertexOutput input) : COLOR0
{
    return float4(ToDisplay(CutterFaceRadiance(input)), 1);
}

//The dithered cutter (#794): BallDitherPS's clip, then the face
#if OPENGL
float4 BallCutterDitherPS(CueVertexOutput input, float2 vpos : VPOS) : COLOR0
{
#else
float4 BallCutterDitherPS(CueVertexOutput input) : COLOR0
{
    float2 vpos = input.Position.xy;
#endif
    float noise = DissolveNoise(floor(vpos / DissolvePixelSize));
    float dissolve = input.DissolveRipple.x;

    clip(dissolve >= 0 ? noise - dissolve : -dissolve - noise);

    return BallCutterPS(input);
}

technique PotatoBallCutter
{
    pass P0
    {
        VertexShader = compile POTATO_VS PotatoBallCueVS();
        PixelShader = compile POTATO_PS BallCutterPS();
    }
};

technique PotatoBallCutterDither
{
    pass P0
    {
        VertexShader = compile POTATO_VS PotatoBallCueVS();
        PixelShader = compile POTATO_PS BallCutterDitherPS();
    }
};

//THE BAND (#804): PotatoLit for the drain's gold band, whose seams with the stone and with the pit sheath are no edge of
//any mesh - the band goes UNDER them, and where the depth test cut it was the longest staircase left in the frame once
//the outlines had their fins. Every vertex of the band says how high it stands off the surface it lies on and which
//kind of seam its run makes (FunnelRimsMesh), and the pixel fades the band out over its last pixel above that surface
//instead: the coverage is the height above the seam's, over the height's change across one pixel.
struct BandInput
{
    float4 Position : POSITION0;
    float3 Normal : NORMAL0;
    //x the height off the surface, y the seam: 0 none (the glass), 1 the stone, 2 the pit, when it is there
    float2 Band : TEXCOORD0;
};

//PotatoVS, with the band's two figures riding where a ball's dissolve and ripple do
VertexOutput PotatoBandVS(BandInput input, InstanceInput instance)
{
    VertexInput plain;
    plain.Position = input.Position;
    plain.Normal = input.Normal;

    VertexOutput output = PotatoVS(plain, instance);
    output.DissolveRipple = float3(input.Band, 0);

    return output;
}

float4 BandPS(VertexOutput input) : COLOR0
{
    float height = input.DissolveRipple.x;
    float seam = input.DissolveRipple.y;

    //The stone's seam always, the pit's when the pit is there, the glass's never
    float fades = seam > 1.5 ? BandSeam.y : step(0.5, seam);
    float coverage = saturate((height - BandSeam.x) / max(fwidth(height), 1e-5));

    return LitPS(input) * lerp(1, coverage, fades);
}

//A SURFACE LIT AT THE VERTEX (#829): PotatoLit's whole light taken once per vertex (Shade from the vertex, as the fins'
//PotatoFinLitVS takes it) and interpolated, display-encoded, so its pixel costs one move. For the backdrop's ground and
//scatter, whose pixels are a third of the frame at native and whose surfaces are too far for per-pixel light to show:
//the ground alone through PotatoLit cost 3 ms at 1080p (#829's first measurement).
struct VertexLitOutput
{
    float4 Position : POSITION0;
    float4 Surface : TEXCOORD0;
};

//THE HAZE (#1044): the backdrop melting into the skyline as the desktop's scenes melt theirs - Meadow.fx's, Savanna.fx's,
//Desert.fx's and Mountain.fx's own rule, lerp(colour, HorizonColor, (distance / HorizonHazeDistance)^2), the scene's
//distance and the dome's horizon as the dome draws it (the desert's carried towards its sand). Without it the Pi's ground ran at full strength to the grid's last row and stopped
//there against the sky, and a far ridge was as dark as a near one. Taken at the vertex: it changes over hundreds of units
float3 HazeColor;        //the dome's drawn horizon, display-encoded (PotatoBackdrop.HazeColorOf, PotatoDisplay on the CPU)
float HazeInverseReach;  //one over the scene's HorizonHazeDistance; 0 for no haze (the scenes that stand in their void)

float HazeAt(float3 worldPosition)
{
    float h = saturate(distance(worldPosition, EyePosition) * HazeInverseReach);
    return h * h;
}

VertexLitOutput PotatoVertexLitVS(VertexInput input, InstanceInput instance)
{
    VertexOutput lit = PotatoVS(input, instance);

    VertexLitOutput output;
    output.Position = lit.Position;
    output.Surface = ToScreen(Shade(lit.WorldPosition, lit.WorldNormal, instance.Custom, 1, lit.SceneDiffuse, lit.SceneSpecular, false));
    output.Surface.rgb = lerp(output.Surface.rgb, HazeColor, HazeAt(lit.WorldPosition));

    return output;
}

float4 VertexLitPS(VertexLitOutput input) : COLOR0
{
    return input.Surface;
}

technique PotatoVertexLit
{
    pass P0
    {
        VertexShader = compile POTATO_VS PotatoVertexLitVS();
        PixelShader = compile POTATO_PS VertexLitPS();
    }
};

//A GROUND OF TWO MATERIALS (#1044): PotatoVertexLit's surface in two albedos, the share of the second carried by the
//mesh in its texture coordinate's x (PotatoTerrainMesh's blend). The vertex lights both (the renderer is white and the two
//albedos are the draw's, so each is Shade's texRgb), and the pixel picks between them across a narrow band of the
//interpolated share. So the edge between the two is as sharp as a pixel, and it follows the share's contour across a
//triangle rather than the triangle's own edges.
//The mountains were two grids, the snow's triangles and the rock's. Split triangle by triangle, the slopes were dark teeth
//with hard edges. A finer grid scattered dark triangles over the snowfields. Blended at the vertex, a cell's mixed corners
//turned the rock beige. Picked at the pixel, the rock stays near-black against bright snow (#504), as Mountain.fx's sharp
//edge has it.
float3 BlendLow;   //the albedo at a share of 0, linear (the mountains' rock, the meadow's dark grass)
float3 BlendHigh;  //the albedo at 1 (the snow, the meadow's sunlit tips)
float2 BlendEdge;  //where the pixel crosses from the first to the second, in the interpolated share: narrow for the
                   //mountains' sharp snow (0.42 to 0.58), the whole range for the meadow's soft tones (0 to 1)

struct BlendVertexInput
{
    float4 Position : POSITION0;
    float3 Normal : NORMAL0;
    float2 Blend : TEXCOORD0;
};

struct BlendOutput
{
    float4 Position : POSITION0;
    float4 Low : TEXCOORD0;    //the surface in the first albedo, lit, display-encoded
    float4 High : TEXCOORD1;   //rgb the surface in the second; w the share
};

BlendOutput PotatoVertexLitBlendVS(BlendVertexInput input, InstanceInput instance)
{
    VertexInput plain;
    plain.Position = input.Position;
    plain.Normal = input.Normal;
    VertexOutput lit = PotatoVS(plain, instance);

    float haze = HazeAt(lit.WorldPosition);
    float4 low = ToScreen(Shade(lit.WorldPosition, lit.WorldNormal, instance.Custom, BlendLow, lit.SceneDiffuse, lit.SceneSpecular, false));
    float4 high = ToScreen(Shade(lit.WorldPosition, lit.WorldNormal, instance.Custom, BlendHigh, lit.SceneDiffuse, lit.SceneSpecular, false));

    BlendOutput output;
    output.Position = lit.Position;
    output.Low = float4(lerp(low.rgb, HazeColor, haze), low.a);
    output.High = float4(lerp(high.rgb, HazeColor, haze), saturate(input.Blend.x));

    return output;
}

float4 VertexLitBlendPS(BlendOutput input) : COLOR0
{
    return float4(lerp(input.Low.rgb, input.High.rgb, smoothstep(BlendEdge.x, BlendEdge.y, input.High.w)), input.Low.a);
}

technique PotatoVertexLitBlend
{
    pass P0
    {
        VertexShader = compile POTATO_VS PotatoVertexLitBlendVS();
        PixelShader = compile POTATO_PS VertexLitBlendPS();
    }
};

//THE SAME TWO ALBEDOS CROSSED AT THE VERTEX (#1044): for a ramp too soft for the pixel's pick to show, the cavern's rock
//from wet stone to flowstone. The albedo is mixed at the vertex and lit once there, and the pixel is one move, as
//PotatoVertexLit's: picked at the pixel, the rock - most of the cavern's frame - cost 0.6 ms at native
VertexLitOutput PotatoVertexLitRampVS(BlendVertexInput input, InstanceInput instance)
{
    VertexInput plain;
    plain.Position = input.Position;
    plain.Normal = input.Normal;
    VertexOutput lit = PotatoVS(plain, instance);

    float3 albedo = lerp(BlendLow, BlendHigh, smoothstep(BlendEdge.x, BlendEdge.y, saturate(input.Blend.x)));

    VertexLitOutput output;
    output.Position = lit.Position;
    output.Surface = ToScreen(Shade(lit.WorldPosition, lit.WorldNormal, instance.Custom, albedo, lit.SceneDiffuse, lit.SceneSpecular, false));
    output.Surface.rgb = lerp(output.Surface.rgb, HazeColor, HazeAt(lit.WorldPosition));
    return output;
}

technique PotatoVertexLitRamp
{
    pass P0
    {
        VertexShader = compile POTATO_VS PotatoVertexLitRampVS();
        PixelShader = compile POTATO_PS VertexLitPS();
    }
};

//PUFFS (#1044): soft round billboards that rise, grow and fade on a clock, for the steam over the volcano's vents, the
//ash out of its crater and the savanna's campfires and their smoke, which the Pi drew none of. Every puff's whole life
//is worked out in the vertex shader from its emitter, its phase and the time (as PotatoSkyStars lays out its quads), so the
//buffer is built once and a kind of puff is one draw. Smoke is alpha-blended, flame added; the host picks the blend.
float PuffTime;          //seconds
float3 PuffColor;        //linear radiance, curved at the vertex
float4 PuffMotion;       //x: how far a puff rises over its life; y: its life, seconds; z: how much it grows over it (times
                         //its size, negative to taper, a flame); w: its opacity at its thickest
float2 PuffWind;         //how far it drifts over its life, x and z
float PuffSize;          //its half-size at birth, world units

struct PuffInput
{
    float4 Position : POSITION0;  //the emitter
    float4 Look : COLOR0;         //r: the puff's phase in its life; g: its size; b: its rise; a: its strength (each a share)
    float2 Corner : TEXCOORD0;    //the quad's corner, -1 to 1
};

struct PuffOutput
{
    float4 Position : POSITION0;
    float4 Color : TEXCOORD0;
    float2 Corner : TEXCOORD1;
};

PuffOutput PuffVS(PuffInput input)
{
    float age = frac(PuffTime / PuffMotion.y + input.Look.r);
    float3 centre = input.Position.xyz + float3(PuffWind.x * age, PuffMotion.x * (0.6 + 0.8 * input.Look.b) * age, PuffWind.y * age);
    float size = PuffSize * (0.6 + 0.8 * input.Look.g) * max(1.0 + PuffMotion.z * age, 0.05);

    //Laid out square to the eye
    float4 view = mul(float4(centre, 1.0), View);
    view.xy += input.Corner * size;

    PuffOutput output;
    output.Position = mul(view, Projection);
    float fade = smoothstep(0.0, 0.12, age) * (1.0 - smoothstep(0.55, 1.0, age));
    output.Color = float4(ToDisplay(PuffColor), PuffMotion.w * input.Look.a * fade);
    output.Corner = input.Corner;
    return output;
}

float4 PuffPS(PuffOutput input) : COLOR0
{
    float a = saturate(1.0 - dot(input.Corner, input.Corner));
    return float4(input.Color.rgb, input.Color.a * a * a);
}

technique PotatoPuffs
{
    pass P0
    {
        VertexShader = compile POTATO_VS PuffVS();
        PixelShader = compile POTATO_PS PuffPS();
    }
};

//SPECKS (#1044): Cavern.fx's glowworms and Circus.fx's bulbs, points a pixel or two wide at any distance, which the Pi drew none
//of. One quad a worm in CavernGeometry.BuildGlowworms' vertices, laid out in the vertex shader by a size in PIXELS (a
//world-sized dot at the far end of the hall is a fraction of a pixel, and a field of those crawls) and lifted a hand's
//width towards the lens in world units, so the rock it hangs on cannot cover it. Its breath and the fog on its way to
//the lens are the vertex's, curved there, and the pixel a soft dot: added, depth-tested, writing no depth.
float3 SpeckColor;      //linear radiance, over 1 so a pixel or two survives the curve
float2 SpeckScale;      //a speck's radius in clip units for a size of 1 (its pixels over half the viewport)
float SpeckFog;         //the fog's density on the way to the lens
float SpeckTime;        //seconds, for the breath
float3 SpeckBreath;     //the breath: its floor, its depth and how fast it goes (a glowworm's slow and deep, a bulb's a faint flicker)

struct SpeckInput
{
    float4 Position : POSITION0;   //the worm
    float4 Corner : TEXCOORD0;     //the quad's corner (xy, -1 to 1), the breath's phase, the size
};

struct SpeckOutput
{
    float4 Position : POSITION0;
    float3 Color : TEXCOORD0;
    float2 Corner : TEXCOORD1;
};

SpeckOutput SpeckVS(SpeckInput input)
{
    SpeckOutput output;
    float3 p = input.Position.xyz;
    float3 toEye = EyePosition - p;
    float distance = length(toEye);
    p += toEye * (0.6 / max(distance, 1e-3));

    float4 clip = mul(mul(float4(p, 1.0), View), Projection);
    clip.xy += input.Corner.xy * SpeckScale * (input.Corner.w * clip.w);
    output.Position = clip;

    float breathe = SpeckBreath.x + SpeckBreath.y * sin(SpeckTime * SpeckBreath.z + input.Corner.z);
    output.Color = ToDisplay(SpeckColor * (breathe * exp(-distance * SpeckFog * 0.8)));
    output.Corner = input.Corner.xy;
    return output;
}

float4 SpeckPS(SpeckOutput input) : COLOR0
{
    float a = saturate(1.0 - dot(input.Corner, input.Corner));
    return float4(input.Color * (a * a), 1.0);
}

technique PotatoSpecks
{
    pass P0
    {
        VertexShader = compile POTATO_VS SpeckVS();
        PixelShader = compile POTATO_PS SpeckPS();
    }
};

//TRAILS (#1044): the Grid's light-cycle walls, LightCycle.fx's LightCycleTrail - a strip of (foot, top) pairs back along a
//rider's run from its back wheel, added over the frame and writing no depth, brightest along its top and foot and fading
//to its tail. The fade and the curve are the vertex's; the pixel shapes the wall across its height, with no transcendental.
float3 TrailColor;      //the rider's, linear radiance (LightCycles.COLORS times LightCycle.fx's TRAIL_RADIANCE)

struct TrailInput
{
    float4 Position : POSITION0;
    float2 Data : TEXCOORD0;      //x: 0 at the cycle to 1 at the tail; y: 0 at the foot to 1 at the top
};

struct TrailOutput
{
    float4 Position : POSITION0;
    float3 Color : TEXCOORD0;     //the middle of the wall, display-encoded
    float3 Edge : TEXCOORD1;      //the top and foot, display-encoded
    float Height : TEXCOORD2;
};

TrailOutput TrailVS(TrailInput input)
{
    TrailOutput output;
    output.Position = mul(mul(input.Position, View), Projection);

    //LightCycle.fx's pow(1 - age, 1.5), as (1 - age) times its square root's stand-in, the age itself
    float left = saturate(1.0 - input.Data.x);
    float fade = left * lerp(left, 1.0, 0.5);
    output.Color = ToDisplay(TrailColor * (0.35 * fade));
    output.Edge = ToDisplay(TrailColor * (1.55 * fade));
    output.Height = input.Data.y;
    return output;
}

float4 TrailPS(TrailOutput input) : COLOR0
{
    //LightCycle.fx's TRAIL_EDGE: a tenth of the height at the top and the foot runs bright
    float edge = saturate(max(input.Height - 0.9, 0.1 - input.Height) * 10.0);
    return float4(lerp(input.Color, input.Edge, edge * edge * (3.0 - 2.0 * edge)), 1.0);
}

technique PotatoTrail
{
    pass P0
    {
        VertexShader = compile POTATO_VS TrailVS();
        PixelShader = compile POTATO_PS TrailPS();
    }
};

//THE CITIES' WINDOWS (#1044): a tower's wall lit at the vertex as PotatoVertexLit's, and its windows laid out as
//City.fxh's CityPS lays them out. A wall margin is held at every edge, and as many windows as fit at the config's pitch
//are spread evenly across the interior. The towers are the backdrop's nearest and largest surfaces. Without windows the
//neon city was black boxes and the day city beige ones, and the two scenes lost what makes them cities. The desktop's
//facade program (its kinds, frames, sills, bars, grain and signs) is its dearest pixel.
//
//Here the vertex lays the grid out, and the windows themselves are a baked tile of eight by eight (PotatoBackdrop's
//FacadeTile) read once a pixel. Its red is where the cell is glass, its green where the glass is lit (the config's lit
//share, rolled per window), and its blue each window's pick between the two lamps. Each tower reads the tile moved by
//whole cells of its own, so no two wear one pattern. The tile's mips give a far tower its windows' average, which is
//CityPS's band-limiting for nothing. Computed per pixel (the cell, its roll, the edges, the fade), the windows cost the
//Pi 2.4 to 2.9 ms at native.
//
//The colours are the CPU's, display-encoded once a frame (PotatoDisplay.ToDisplay): the dark glass, and two lamps - the
//day city's warm and cool, the neon city's magenta and cyan.
float2 FacadePitch;      //CitySceneConfig.WindowPitchX/Y: the target spacing of the windows across and up
float FacadeMargin;      //WindowMargin: the wall kept at every edge of a face
float FacadeNeon;        //1 in the neon city: the lamp is the tower's colour, and the tile's blue says which windows spark the other
float3 FacadeGlass;      //the dark pane, display-encoded
float3 FacadeLampA;      //the day city's warm lamp, or the neon city's magenta; display-encoded
float3 FacadeLampB;      //the day city's cool lamp, or the neon city's cyan

texture FacadeTile;
sampler2D FacadeSampler = sampler_state
{
    Texture = <FacadeTile>;
    AddressU = Wrap;
    AddressV = Wrap;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = Linear;
};

//PotatoBackdrop.FACADE_TILE_WINDOWS: the windows across the tile
#define FACADE_TILE_WINDOWS 8.0

struct FacadeOutput
{
    float4 Position : POSITION0;
    float4 Surface : TEXCOORD0;  //the wall lit at the vertex, display-encoded
    float4 Grid : TEXCOORD1;     //xy: the face in cells from the interior's corner; zw: the cells across and up
    float4 Building : TEXCOORD2; //x: whether this face carries windows; y: the tower's lamp in the neon city; zw: its tile's shift
    float Haze : TEXCOORD3;      //the haze over the wall and its windows alike
};

//Clouds.fxh's hash, frac/dot/multiply only: one roll in [0,1) off a point
float FacadeRoll(float2 p)
{
    float3 p3 = frac(float3(p.x, p.y, p.x) * 0.1031);
    p3 += dot(p3, float3(p3.y, p3.z, p3.x) + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

FacadeOutput PotatoFacadeVS(VertexInput input, InstanceInput instance)
{
    VertexOutput lit = PotatoVS(input, instance);

    FacadeOutput output;
    output.Position = lit.Position;
    //⚠ A city box's custom vector is not an occluder: City.cs carries the facade kind, the cornice flag and the tower's
    //anchor in it (#1066). The lighting gets the open vector (0, 0, 0, 1) here, as the desktop's CityPS hands its own;
    //the city's instances were overwritten with it before (PotatoBackdrop.Opened), which lost the anchor.
    output.Surface = ToScreen(Shade(lit.WorldPosition, lit.WorldNormal, float4(0, 0, 0, 1), 1, lit.SceneDiffuse, lit.SceneSpecular, false));

    //A tower is the unit box scaled and placed: its centre is the instance's translation and its size the lengths of
    //the three axes. The windows are laid out on the box; the roll is the building's, off the anchor every box of the
    //tower carries in Custom.zw (#1066), so an L's wing, a podium's tower and a leaning tier share it
    float3 centre = instance.WorldRow4.xyz;
    float3 size = float3(length(instance.WorldRow1.xyz), length(instance.WorldRow2.xyz), length(instance.WorldRow3.xyz));

    //Which world axis runs across this face, and the face's own frame from the centre; vertical is always world Y
    float3 normal = normalize(lit.WorldNormal);
    float facingX = step(abs(normal.z), abs(normal.x));
    float3 fromCentre = lit.WorldPosition - centre;
    float2 along = float2(lerp(fromCentre.x, fromCentre.z, facingX), fromCentre.y);
    float2 halfSize = float2(lerp(size.x, size.z, facingX), size.y) * 0.5;

    //The interior after the margin, the whole windows that fit at the pitch, and the pitch that fills it evenly. A face
    //has vertices of its own, so these are one value across it, and the position in cells is linear across it
    float2 interior = halfSize - FacadeMargin;
    float2 count = floor(interior * 2.0 / FacadePitch + 0.5);
    float2 cellPitch = interior * 2.0 / max(count, 1.0);
    output.Grid = float4((along + interior) / cellPitch, count);

    //Roofs carry none, and a face too small for one window none. The tower's roll picks its neon lamp and moves its tile
    //by whole cells
    float vertical = 1.0 - step(0.5, abs(normal.y));
    float roll = FacadeRoll(floor(instance.Custom.zw * 0.37));
    output.Building = float4(step(1.0, count.x) * step(1.0, count.y) * vertical, step(0.5, roll),
        floor(roll * 64.0), floor(frac(roll * 13.0) * 64.0));
    output.Haze = HazeAt(lit.WorldPosition);

    return output;
}

float4 PotatoFacadePS(FacadeOutput input) : COLOR0
{
    //Only the interior's cells: the margin is wall
    float2 grid = input.Grid.xy;
    float inside = step(0.0, grid.x) * step(grid.x, input.Grid.z) * step(0.0, grid.y) * step(grid.y, input.Grid.w) * input.Building.x;

    float3 tile = tex2D(FacadeSampler, (grid + input.Building.zw) * (1.0 / FACADE_TILE_WINDOWS)).rgb;

    //The day city: the window's own pick. The neon city: the tower's colour, or the other where the tile says it sparks
    float pick = lerp(tile.b, abs(input.Building.y - tile.b), FacadeNeon);
    float3 lamp = lerp(FacadeLampA, FacadeLampB, pick);

    float3 colour = lerp(input.Surface.rgb, FacadeGlass, tile.r * inside);
    colour = lerp(colour, lamp, tile.g * inside);
    colour = lerp(colour, HazeColor, input.Haze);

    return float4(colour, input.Surface.a);
}

technique PotatoFacade
{
    pass P0
    {
        VertexShader = compile POTATO_VS PotatoFacadeVS();
        PixelShader = compile POTATO_PS PotatoFacadePS();
    }
};

technique PotatoBand
{
    pass P0
    {
        VertexShader = compile POTATO_VS PotatoBandVS();
        PixelShader = compile POTATO_PS BandPS();
    }
};

technique PotatoFinLit
{
    pass P0
    {
        VertexShader = compile POTATO_VS PotatoFinLitVS();
        PixelShader = compile POTATO_PS FinLitPS();
    }
};

technique PotatoFinTextured
{
    pass P0
    {
        VertexShader = compile POTATO_VS PotatoFinTexturedVS();
        PixelShader = compile POTATO_PS FinTexturedPS();
    }
};

technique PotatoBallFlat
{
    pass P0
    {
        VertexShader = compile POTATO_VS PotatoBallVS();
        PixelShader = compile POTATO_PS BallFlatPS();
    }
};

technique PotatoBallRim
{
    pass P0
    {
        VertexShader = compile POTATO_VS PotatoBallRimVS();
        PixelShader = compile POTATO_PS BallRimPS();
    }
};
