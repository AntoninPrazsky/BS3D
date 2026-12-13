//Draws Mars (#277): rust-red cratered ground under a dusty, horizon-bright dome - the sixteenth scene, and
//deliberately NOT a red-palette copy of the Moon (#125). The real Moon has no atmosphere at all, which is
//the only reason that scene replaces the sky and closes its horizon with curvature; Mars keeps a (thin)
//atmosphere, so it is an ordinary IsSolidTerrainScene backdrop - real ground under an ordinary dome, one
//more of the nineteen SkyDome palettes rather than a domeless void.
//
//Two draws of one frame (the ground's techniques beside MarsTerrain: its reduced program, the bank's two, their depth
//twins, and on DirectX the bake and the ground that reads it, THE BAKE below):
//  - MarsTerrain: the crater field derived from Moon.fx's (MarsCraterLayer and MarsCraterField here, TurnCrater and MareBase
//    shared with it through Craters.fxh since #581), generic height-field math with nothing Moon-specific in it, but
//    with Mars's own chance of a crater per octave (a plain's, not the Moon's highland: HOW MANY CRATERS below, #1167)
//    and none of the Moon's shadow terms (#579), retextured rust/ochre instead of
//    grey, on the outback's plumbing instead of the Moon's: an ordinary sun-and-dome light rig, the shared
//    cloud shadow (Clouds.fxh), and a two-stage haze fade to the dome's own horizon colour (the outback's until #967) -
//    NOT the Moon's curvature-and-highland-belt, which exists purely because the Moon has no air to fade
//    into. There is no highland belt here; the ordinary haze closes the horizon the way the desert's and
//    the outback's does. Standing on it: two lattices of boulders and pebbles, derived from the outback's RockLayer
//    (no longer its twin, #579) and retuned from a skyline of monoliths to the litter of stones a rover
//    photograph shows, dark volcanic basalt rather than more of the ground's own rust.
//  - MarsMoons: Phobos and Deimos, two small analytic potatoes (ray-ellipsoid bodies with craters, #744)
//    composited over the dome and the terrain - space's full-screen-quad machinery (the shared corner quad,
//    ViewRayBasis), scissored to each moon's box on the screen (#1138, MOON_CONE_SCALE below), depth-READ
//    against the depth MarsTerrain just wrote (Moon.fx's own measured reason:
//    depth-read after the ground, never before it) so a moon low enough to sit behind a crater rim is occluded
//    by it, and ALPHA-BLENDED (unlike the Moon's opaque sky pass) so the dome and the terrain show through
//    everywhere neither moon covers, and part of the dome in front of the moons as well: the airlight. No
//    continents, no clouds, no atmosphere rim - that is the Moon's Earth, and neither of these moons has an
//    atmosphere of its own to put one on.
//
//DELIBERATELY NOT IN THIS PASS (see issue #277's own open questions, and MarsSceneConfig's doc): a
//foreground dust-haze/dust-devil overlay (Spray.fx's or the volcano's ash's machinery). A real gap, left
//for later - it does not block a shippable scene the way a bare, stoneless plain would have.
//
//Everything is written in LINEAR RADIANCE into the HDR target. Built by all three executables out of this
//directory, Shader Model 5.0.

#include "ShaderTarget.fxh"

#include "Clouds.fxh"
//The sun's cast shadows (#469, in this scene since #471): SceneRenderer renders the map before the scene
//pass and this reads it. See Shadows.fxh for what casts and what a receiver owes.
#include "Shadows.fxh"
#include "Noise.fxh"

float4x4 View;
float4x4 Projection;

float3 CameraPosition;

#include "FarField.fxh"

//Towards the sun, and the sun's own radiance (the lit-cloud colour the weather uses, tinted by the dome) -
//shared between the MarsTerrain and MarsMoons techniques, so the moons are lit by the same sun the ground is.
float3 SunDirection;
float3 SunColor;

//The current dome's gradient in LINEAR radiance - zenith overhead, horizon at the skyline. Mars's own dome
//(the nineteenth SkyDome palette) gets BRIGHTER near the horizon than at the zenith - the opposite of
//Earth's blue-zenith Rayleigh falloff - but nothing here assumes which end is which; it just reads whatever
//the current dome states.
float3 ZenithColor;
float3 HorizonColor;

//Where the flat grid is pinned this frame (camera XZ snapped to a cell), so the terrain sits still in the
//world while the mesh slides under it
float2 OriginXZ;

//Radius of the island's footprint cut out of the terrain around the world origin. 0 with no island drawn (the
//map editor's I off).
float IslandHoleRadius;

//The plain: its mean level (the island's foot), and the clearing it stands in - gates the crater field only,
//never a plain's-worth of undulation, the same shape every solid-terrain sibling uses around the round island.
float MarsLevelY;
float ClearingRadius;
float ClearingTransition;

//Peak height of the crater field out in the far field (world units over the whole three-octave sum).
float CraterAmplitude;

//The stone field: two lattices of boulders and pebbles standing on the plain (RockLayer below, ported
//verbatim from Outback.fx). Spacing/seed pairs are unrelated so the two grids share no lines.
float RockSpacing;
float RockChance;
float RockHeight;
float PebbleSpacing;
float PebbleChance;
float PebbleHeight;

//Rust reflectance (linear): the deep oxidised iron of the plain and the paler, dustier rust of fresh crater
//rims and settled patches.
float3 RustColor;
float3 RustColorPale;

//How strongly a crater's raised rim brightens towards RustColorPale (freshly excavated material).
float EjectaBrightness;

//The stones' own reflectance (linear): dark volcanic basalt in shadow, its sunlit facets dusted with the
//same rust the ground wears - the one thing on the plain that is not red in the shade.
float3 BoulderColorDeep;
float3 BoulderColorBright;

//How rough a stone's own face is (world units of relief) - the scale below its silhouette.
float RockRelief;

//Fine surface: peak height of the pixel-scale relief (world units) and the near-camera grain strength.
float MicroReliefStrength;
float GrainStrength;

//How much of the sky's hemisphere light fills the plain.
float AmbientStrength;

//THE SKYLINE: a ring of layered mesas and buttes out in the dust (see MesaField). How tall they stand, the radius
//the ring begins at, and how much of the ring is mesa rather than plain (a threshold on the noise that shapes
//them - higher is fewer, smaller mesas).
float MesaHeight;
float MesaInnerRadius;
float MesaThreshold;

//The sediment a mesa's cliffs are cut through: pale and dark layers, and how many a world unit of height holds.
float3 StrataColorPale;
float3 StrataColorDark;
float StrataFrequency;

//Dark basaltic sand lying in drifts on the flats, and how much of the plain it covers.
float3 SandColor;
float SandCoverage;

//Flat pale slabs of bedrock showing through the dust, cracked, and how much of the near plain they cover.
float3 SlabColor;
float SlabCoverage;

//Airborne rust dust: how far the haze is carried from the dome's own horizon colour towards HazeTint - the
//outback's own two-stage fade (see MarsTerrainPS), so Mars's distance stays rust-coloured under any dome
//rather than borrowing whatever hue that dome happens to be.
float3 HazeTint;
float DustStrength;
float HorizonHazeDistance;

//--- The moons -------------------------------------------------------------------------------------------

//Recovers the view ray per pixel for the full-screen MarsMoons pass - space's own trick (the far plane is a
//plane in world space and screen-to-far-plane is affine, so interpolating it across the quad is exact).
float4x4 ViewRayBasis;  //the lens's axes over the projection's slopes - see SkyRay.Basis

float3 PhobosDirection;      //normalized
float PhobosAngularRadius;   //radians
float3 PhobosColor;          //linear

float3 DeimosDirection;      //normalized
float DeimosAngularRadius;   //radians
float3 DeimosColor;          //linear

float MoonTransmission;      //the share of a moon's own light the dust lets through
float MoonAirlight;          //the share of the dome behind a moon that still shows in front of it
float3 MarsshineColor;       //linear: the planet's own sunlit ground lighting the moons' Mars-facing side

//=====================================================================================================
//The terrain
//=====================================================================================================

#include "Mars/Field.fxh"

struct MarsTerrainVertexInput
{
    float4 Position : POSITION0;
};

struct MarsTerrainVertexOutput
{
    float4 Position : SV_POSITION;
    float3 WorldPosition : TEXCOORD0;
};

MarsTerrainVertexOutput MarsTerrainVS(MarsTerrainVertexInput input)
{
    MarsTerrainVertexOutput output;

    float2 worldXZ = input.Position.xz + OriginXZ;

    float ejectaUnused, rockShapeUnused, mesaUnused;
    float height = MarsHeight(worldXZ, ejectaUnused, rockShapeUnused) + MesaField(worldXZ, mesaUnused)
        + BigCraters(worldXZ, SunDirection).Height;
    float3 worldPosition = float3(worldXZ.x, height, worldXZ.y);

    output.WorldPosition = worldPosition;
    output.Position = mul(mul(float4(worldPosition, 1.0), View), Projection);

    return output;
}

#include "Mars/Surface.fxh"

#include "Mars/Moons.fxh"

//Two programs from one body, the forest's and the meadow's pattern. "MarsTerrain" is the authored ground;
//"MarsTerrainReduced" drops the sand drifts with their ripples, the bedrock slabs with their cracks and the
//strata's wobble - the ground's added noise - and keeps the mesas, which are geometry and must be lit the same
//on every tier. SceneRenderer.SceneDetail picks; the Game's Low tier takes the reduced one.
//THE CUTS (#1097): the island's hole, the far ring's inner square and the ground under the bank. A program that may
//discard writes its depth after it has run, so while it writes depth nothing in its own draw is rejected early. Where
//the scene supersamples (High and Ultra) the depth is laid first by the cuts alone (MarsTerrainDepth and
//MarsTerrainReducedDepth, below) and this program then shades the whole ground on it, writing none; below that the
//ground is one pass with this program, as it always was (TerrainGridCache says why).
//The cutting entry points and the depth twins call this themselves, before anything else: written that way both
//profiles compile a cutting program to the instructions it had before the cuts had a name
//(docs/rendering/opengl-es.md).
//⚠ Every clip() of this ground belongs in here. One its program makes anywhere else, which the depth twin does
//not, leaves the twin's depth where no colour is written: on High and Ultra a hole, through which whatever was drawn
//before the ground shows (TerrainDepthTwinSourceTests fails on it). Below those tiers nothing would show it.
void MarsCuts(float2 xz)
{
    clip(length(xz) - IslandHoleRadius);
    FarRingClip(xz);

    //Under the bank, which is the plain too (#983, BankCover.fxh): shaded there, not here
    clip(UnderBank(xz) ? -1.0 : 1.0);
}

float4 MarsTerrain(MarsTerrainVertexOutput input, bool detail)
{
    float3 worldPosition = input.WorldPosition;

    return MarsGroundAt(worldPosition, float3(0.0, 1.0, 0.0), false, detail);
}

float4 MarsTerrainPS(MarsTerrainVertexOutput input) : COLOR
{
    MarsCuts(input.WorldPosition.xz);
    return MarsTerrain(input, true);
}

float4 MarsTerrainReducedPS(MarsTerrainVertexOutput input) : COLOR
{
    MarsCuts(input.WorldPosition.xz);
    return MarsTerrain(input, false);
}

//THE BANK AGAINST THE DRUM (#983): IslandBerm's mesh worn in the rust itself, as the forest's floor and the Moon's dust
//are, so the drum rises out of the plain's own ground and not out of a ring of flat colour laid round it
struct MarsBankVertexInput
{
    float4 Position : POSITION0;
    float3 Normal : NORMAL0;
    float2 TextureCoordinate : TEXCOORD0;
};

struct MarsBankVertexOutput
{
    float4 Position : SV_POSITION;
    float3 WorldPosition : TEXCOORD0;
    float3 Normal : TEXCOORD1;
};

MarsBankVertexOutput MarsBankVS(MarsBankVertexInput input)
{
    MarsBankVertexOutput output;
    output.WorldPosition = input.Position.xyz;
    output.Normal = input.Normal;
    output.Position = mul(mul(float4(input.Position.xyz, 1.0), View), Projection);
    return output;
}

float4 MarsBankPS(MarsBankVertexOutput input) : COLOR { return MarsGroundAt(input.WorldPosition, normalize(input.Normal), true, true); }
float4 MarsBankReducedPS(MarsBankVertexOutput input) : COLOR { return MarsGroundAt(input.WorldPosition, normalize(input.Normal), true, false); }

technique MarsBank
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MarsBankVS();
        PixelShader = compile PS_SHADERMODEL MarsBankPS();
    }
};

technique MarsBankReduced
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MarsBankVS();
        PixelShader = compile PS_SHADERMODEL MarsBankReducedPS();
    }
};

technique MarsTerrain
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MarsTerrainVS();
        PixelShader = compile PS_SHADERMODEL MarsTerrainPS();
    }
};

technique MarsTerrainReduced
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MarsTerrainVS();
        PixelShader = compile PS_SHADERMODEL MarsTerrainReducedPS();
    }
};

//THE DEPTH ALONE (#1097): each technique the camera grid or the far ring draws with, again with nothing but its cuts
//in the pixel program (<technique>Depth). Where the scene supersamples, the grid's depth is laid with these first and
//the ground is then shaded on it without writing depth, and so is the ring: a pixel a nearer rise hides is thrown
//away before its program runs, whichever way the lens looks, and a discard costs nothing in a program that writes no
//depth (TerrainGridCache.DrawSeenBlocks, FarField.DrawRing). The vertex program is the technique's own, or the two depths
//would not be the same bits. DirectX only: OpenGL ES does not promise one depth from two programs, and there every
//draw is the one pass it was.
#if !OPENGL
float4 MarsGroundDepthPS(MarsTerrainVertexOutput input) : COLOR
{
    MarsCuts(input.WorldPosition.xz);
    return 0.0;
}

technique MarsTerrainDepth
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MarsTerrainVS();
        PixelShader = compile PS_SHADERMODEL MarsGroundDepthPS();
    }
};

technique MarsTerrainReducedDepth
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MarsTerrainVS();
        PixelShader = compile PS_SHADERMODEL MarsGroundDepthPS();
    }
};
#endif

#include "Mars/Bake.fxh"

technique MarsMoons
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MarsMoonsVS();
        PixelShader = compile PS_SHADERMODEL MarsMoonsPS();
    }
};

//--- The height probe (#590, #1362) ----------------------------------------------------------------------------

//OffworldGround.MarsGround's field for the Testbed's mirrorcheck (see HeightProbe.fxh): the height MarsTerrainVS
//displaces its grid by, MarsHeight with the mesas and the big craters it adds itself.
float MarsProbeHeight(float2 p)
{
    float ejecta, rockShape, mesa;
    return MarsHeight(p, ejecta, rockShape) + MesaField(p, mesa) + BigCraters(p, SunDirection).Height;
}

#define HEIGHT_PROBE_MIRRORED(p) MarsProbeHeight(p)
#include "HeightProbe.fxh"
