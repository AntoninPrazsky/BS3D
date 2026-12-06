//Draws the Australian outback (#112, rebuilt for the horizon in #967): weathered red monoliths standing on a wide,
//near-flat spinifex plain, the round stone island in a clearing among them. It is the arid sibling of the Sahara
//next door in the enum, and the two are deliberately nothing alike to look at - the desert is golden dunes with a
//braided ripple surface and no silhouette but its own crests, this is RED ground under ROCK: a skyline of
//Uluru-style bornhardts buttressed by the gullies water has cut down their flanks, Kata Tjuta's clustered domes,
//and the long shadows both throw across the plain.
//
//THE ONE HEIGHT FIELD, DRAWN BY TWO KINDS OF MESH (#967). OutbackHeight is the land everywhere - the plain's swell,
//the monoliths and the boulder outcrops - and TerrainMirror.Outback copies it term for term. What draws it:
//
//  * THE PLAIN: the camera grid and the far ring (technique Outback), which carry the swell alone, so the plain - most
//    of any frame - pays for neither rock lattice. It runs on under the formations, which are drawn first.
//  * THE ROCK: one polar mesh per formation (technique OutbackRock), instanced, laid over its footprint and
//    displaced by the whole field. It is fine enough for a near-vertical wall at any distance, where the grid's
//    2.5-unit cells and the far ring's 432 cells round the arena could not hold one: past the grid every formation
//    used to come out as a flat-topped trapezoid with 45-degree sides - the "hats" the owner named. Its rim lies on
//    the plain (a footprint, an ellipse round the formation, holds it talus included), so there the two are one surface.
//    The plain stopped on the footprints until #1227, and the far ring's flat cells leave the swell by up to half a unit:
//    seen edge on, a ray slipped under the far side of the hole and met nothing, a white dash of sky across the plain.
//
//THE FORMATIONS, in the order the eye takes them: their outline (six kinds, KIND_... below), the light and shade on them
//(cast shadows across the plain and into their own clefts - OutbackSunBake), then their skin (beds, varnish streaks,
//flaking, the scree under them). Their pixels never evaluate the height field: what they need of it is baked once
//(OutbackShapeBake, see RockShapes). The plain's texture is spinifex. The air is an
//extinction by distance towards the colour the sky is drawn at the skyline, so a far formation keeps its own
//colour and stands darker than the sky behind it (see the air, at the end of ShadeOutback).
//
//Shader Model 5.0, built once in Prazsky.Shaders for all three executables. The sky is the current dome's
//gradient in linear radiance, every procedural feature band-limits against the pixel footprint, and the cloud
//shadow is the one shared field in Clouds.fxh (with no deck pushed, or one CloudField.SuppressOn zeroed,
//CloudSunlight is a flat 1.0).

#include "ShaderTarget.fxh"

#include "Clouds.fxh"
//The sun's cast shadows (#469, in this scene since #471): SceneRenderer renders the map before the scene
//pass and this reads it. See Shadows.fxh for what casts and what a receiver owes.
#include "Shadows.fxh"

//The shared noise library: gradient noise for the plain's swell and the rock's buttresses, Voronoi for the
//spinifex hummocks. Its gradient noise fades QUINTICALLY, which matters because these fields drive a normal.
#include "Noise.fxh"
#include "BankCover.fxh"

float4x4 View;
float4x4 Projection;

float3 CameraPosition;

#include "FarField.fxh"

//Towards the sun, and the sun's own radiance (the lit-cloud colour the weather uses, tinted by the dome)
float3 SunDirection;
float3 SunColor;

//The current dome's gradient in LINEAR radiance - zenith overhead, horizon at the skyline
float3 ZenithColor;
float3 HorizonColor;

//Where the flat grid is pinned this frame (camera XZ snapped to a cell), so the terrain sits still in the
//world while the mesh slides under it
float2 OriginXZ;

//Radius of the island's footprint cut out of the terrain around the world origin. 0 with no island drawn.
float IslandHoleRadius;

//The plain: its mean level (the island's foot) and the amplitude of the broad swell. Deliberately small - a
//gibber plain IS flat, and the drama here is what stands on it.
float OutbackLevelY;
float PlainRelief;

//The clearing the island stands in: how near the axis a formation's edge may come. It gates the FORMATIONS, each whole or
//not at all (see RollRock), and never the plain's swell, so there is no ramped mean anywhere to read as a bowl.
float ClearingRadius;

//The monoliths: how far apart their lattice cells sit, how many cells carry one, and how tall the tallest
//loaf stands over the plain. The small outcrops are the same three dials an octave down.
float RockSpacing;
float RockChance;
float RockHeight;
float OutcropSpacing;
float OutcropChance;
float OutcropHeight;

//How tall a cluster's tallest dome may stand against RockHeight
float ClusterHeight;

//The gullies: roughly how many run round a loaf (a radius in the noise's domain), how deeply they cut into its
//radius, and how black the water-stained streaks down the walls run.
float RibCount;
float RibDepth;
float VarnishStrength;

//The flaking: how pale the rock is where its oxidised skin has come away, and how much of the lower wall it
//claims. And how dark the hollows at a wall's foot are - 0 leaves the foot lit like the face above it.
float3 FlakeColor;
float FlakeStrength;
float CaveShade;

//How rough the rock's own face is, in world units of relief - the scale below the gullies.
float RockRelief;

//The spinifex: world units between tussocks, how big they grow where they grow (a radius, not an opacity),
//and how high they stand.
float SpinifexSpacing;
float SpinifexCover;
float SpinifexRelief;

//THE CRUST (#776): 1 at High and Ultra, 0 below. The owner: "details are missing"; every reference (776-klein,
//776-zimage) draws the bare earth between the tussocks as a crust cracked into plates a hand or two across and mottled
//lighter and darker over a few metres. Both are under a pixel past a few tens of metres, so they fade with the footprint
//and are computed only where they can be seen, behind a branch on this and on the footprint. The gibber on it is
//geometry (OutbackPlanting): painted here, a stone with no silhouette read as a hole in the earth at any low angle.
float GroundDetail;
static const float CRACK_SCALE = 2.4;      //crust plates per world unit (a unit is about a metre)
static const float CRACK_WIDTH = 0.045;    //a crack's half-width, in plates (F2 - F1)
static const float CRACK_DEPTH = 0.32;     //how dark a crack goes
static const float CRUST_PIXELS = 6.0;     //the fewest pixels a plate spans where the crust is drawn (whole at twice that)

//Reflectances, all LINEAR radiance.
float3 RockColorDeep;
float3 RockColorBright;
float3 VarnishColor;
float3 BedColorPale;   //the palest of the beds a butte is painted in
float3 SoilColor;
float3 SoilColorPale;
float3 SpinifexColor;

//How much of the sky's hemisphere light fills the flats
float AmbientStrength;

//Sunlight thrown back off the lit red sand onto the faces turned towards it (the walls, never the plain)
float SoilBounce;

//How hard the desert varnish glints - the one part of this scene that is not matte
float VarnishGloss;

//The air (#967, #1123): an extinction by distance. HazeDistance is the distance over which the light from a surface
//falls to 1/e; what replaces it is the colour the sky is drawn at the skyline, leaned towards the dust's own hue
//(HazeTint) by DustStrength. HorizonHazeDistance is where FarField begins the last fade into the drawn sky (the
//outback's pass lets it begin later than the far field's usual 600, OutbackBackdrop). Nothing in the air moves: it
//has no clock (#1123, see the end of ShadeOutback).
float3 HazeTint;
float DustStrength;
float HazeDistance;
float HorizonHazeDistance;

//The formations' cast shadows (#967), baked by the OutbackSunBake technique below and read here and by what is planted on
//the plain
#include "TerrainShadow.fxh"

//The bake's own inputs: the square (xy its lowest corner, z its side, w one over the target's side in texels)
//and the direction towards the sun. Read by OutbackSunBake only.
float4 BakeArea;
float3 BakeSun;

#include "Outback/Field.fxh"

#include "Outback/Surface.fxh"

//The plain: the camera grid and the far ring
OutbackVertexOutput OutbackVS(float4 position : POSITION0)
{
    OutbackVertexOutput output;

    //Local grid position + the snapped origin gives the world XZ; the plain is sampled there, so it sits still
    //in the world while the grid slides under it
    float2 worldXZ = position.xz + OriginXZ;
    float3 worldPosition = float3(worldXZ.x, PlainHeight(worldXZ), worldXZ.y);

    output.WorldPosition = worldPosition;
    output.Position = mul(mul(float4(worldPosition, 1.0), View), Projection);

    return output;
}

float4 OutbackPS(OutbackVertexOutput input) : COLOR
{
    float3 worldPosition = input.WorldPosition;

    //Cut the island's footprint out of the terrain (see IslandHoleRadius). 0 (no island drawn) keeps it all.
    clip(length(worldPosition.xz) - IslandHoleRadius);
    FarRingClip(worldPosition.xz);

    //The plain runs on under every formation (#1227): see the header for the cracks it showed while it stopped on them

    //It stops under the bank, which is the plain too (#983, BankCover.fxh)
    clip(UnderBank(worldPosition.xz) ? -1.0 : 1.0);

    return float4(ShadeOutback(worldPosition, false, (RockLook)0, float3(0.0, 1.0, 0.0), false), 1.0);
}

technique Outback
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL OutbackVS();
        PixelShader = compile PS_SHADERMODEL OutbackPS();
    }
};

//Declared after the plain's own technique, which the backdrop leaves current and so must stay the effect's first
//THE BANK AGAINST THE DRUM (#983): IslandBerm's mesh worn in the plain itself - its soil, spinifex and the formations'
//baked shadow - so the drum rises out of the ground and not out of a ring of flat colour laid round it
struct OutbackBankVertexInput
{
    float4 Position : POSITION0;
    float3 Normal : NORMAL0;
    float2 TextureCoordinate : TEXCOORD0;
};

struct OutbackBankVertexOutput
{
    float4 Position : SV_POSITION;
    float3 WorldPosition : TEXCOORD0;
    float3 Normal : TEXCOORD1;
};

OutbackBankVertexOutput OutbackBankVS(OutbackBankVertexInput input)
{
    OutbackBankVertexOutput output;
    output.WorldPosition = input.Position.xyz;
    output.Normal = input.Normal;
    output.Position = mul(mul(float4(input.Position.xyz, 1.0), View), Projection);
    return output;
}

float4 OutbackBankPS(OutbackBankVertexOutput input) : COLOR
{
    return float4(ShadeOutback(input.WorldPosition, false, (RockLook)0, normalize(input.Normal), true), 1.0);
}

technique OutbackBank
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL OutbackBankVS();
        PixelShader = compile PS_SHADERMODEL OutbackBankPS();
    }
};

//The formations: one polar mesh, instanced over every footprint (OutbackBackdrop's rock discs). The mesh is a unit
//disc; each instance carries its footprint's centre and long axis (TEXCOORD1) and its two semi-axes, already
//widened a hair past the ellipse, whether it is a boulder and its number (TEXCOORD2), what its formation is (TEXCOORD3: kind,
//tint, phase and beds, as RockLook has them) and its tile of the bake (TEXCOORD4: its middle, and half its side with the gutter).
struct RockVertexOutput
{
    float4 Position : SV_POSITION;
    float3 WorldPosition : TEXCOORD0;
    float Outcrop : TEXCOORD1;
    float4 Formation : TEXCOORD2;
    float4 DiscAndTile : TEXCOORD3;    //xy: where on the disc, zw: where in the atlas
    float Cell : TEXCOORD4;
};

RockVertexOutput OutbackRockVS(float2 disc : POSITION0, float4 placement : TEXCOORD1, float4 size : TEXCOORD2,
    float4 formation : TEXCOORD3, float4 tile : TEXCOORD4)
{
    RockVertexOutput output;

    float2 along = placement.zw;
    float2 across = float2(-along.y, along.x);
    float2 worldXZ = placement.xy + along * (disc.x * size.x) + across * (disc.y * size.y);
    float3 worldPosition = float3(worldXZ.x, OutbackHeight(worldXZ).Height, worldXZ.y);

    output.WorldPosition = worldPosition;
    output.Position = mul(mul(float4(worldPosition, 1.0), View), Projection);
    output.Outcrop = size.z;
    output.Cell = size.w;
    output.Formation = formation;
    output.DiscAndTile = float4(disc, tile.xy + disc * (tile.z - RockShapesTexel));

    return output;
}

//THE CUT: a boulder's mesh gives way to a monolith's where the two footprints overlap, so no point is drawn twice. It never
//fires on a monolith (Outcrop 0), which is why the monoliths' depth alone (OutbackRockDepth, below) makes no cut at all.
//⚠ So every clip() of the rock belongs in here, and each must spare the monoliths: one that cut a monolith, or one the
//program made elsewhere, would leave the depth laid on High and Ultra where no colour is written, a hole showing whatever
//was drawn before the rock (TerrainDepthTwinSourceTests holds the rock's program to this one clip(), and the clip to `outcrop`).
void OutbackRockCuts(float outcrop, float2 xz)
{
    bool inside = false;

    //Asked of a boulder alone: the monoliths' rolls are dear, and most of the rock on screen is a monolith
    [branch]
    if (outcrop > 0.5) inside = InsideMonolith(xz);

    clip(outcrop > 0.5 && inside ? -1.0 : 1.0);
}

//A pixel's point of the bake
RockLook LookAt(RockVertexOutput input)
{
    float4 baked = tex2Dlod(RockShapesSampler, float4(input.DiscAndTile.zw, 0.0, 0.0));

    RockLook here;
    here.Slope = baked.rg;
    here.Rib = baked.b;
    here.Mask = saturate(baked.a);
    here.Body = saturate(baked.a - 1.0);
    here.Disc = input.DiscAndTile.xy;
    here.Kind = input.Formation.x;
    here.Tint = input.Formation.y;
    here.Phase = input.Formation.z;
    here.Beds = input.Formation.w;
    here.Cell = input.Cell;

    return here;
}

float4 OutbackRockPS(RockVertexOutput input) : COLOR
{
    OutbackRockCuts(input.Outcrop, input.WorldPosition.xz);

    return float4(ShadeOutback(input.WorldPosition, true, LookAt(input), float3(0.0, 1.0, 0.0), false), 1.0);
}

technique OutbackRock
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL OutbackRockVS();
        PixelShader = compile PS_SHADERMODEL OutbackRockPS();
    }
};

//THE MONOLITHS' DEPTH ALONE (#1137). Where the scene supersamples (High and Ultra) the monoliths' discs are drawn first with
//this (their own vertex program, so the two depths are the same bits; no colour written), then shaded on that depth
//without writing it (OutbackRockDiscs.Draw): a loaf's far wall and whatever one formation hides of another are thrown away
//before the dear program runs, and each pixel of rock is shaded once. It is drawn for the monoliths alone, which the cut
//never reaches, so it makes none: the laid depth is the only judge of what is drawn, and a program that cannot discard
//keeps the early depth test inside its own draw. The boulders, whose cut does fire, keep their one pass and so one judge,
//their own program (#1130). One program shades every formation, as before: the monoliths shaded by a program of their own
//without the cut compiled the shading to other instructions and moved pixels. DirectX only, as every terrain's depth twin
//is (docs/rendering/opengl-es.md): OpenGL ES does not promise one depth from two programs. See "How the formations are
//drawn" in docs/scenes/outback.md.
#if !OPENGL
float4 OutbackRockDepthPS(RockVertexOutput input) : COLOR
{
    return 0.0;
}

technique OutbackRockDepth
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL OutbackRockVS();
        PixelShader = compile PS_SHADERMODEL OutbackRockDepthPS();
    }
};
#endif

#include "Outback/Bake.fxh"

//--- The height probe (#590) ----------------------------------------------------------------------------

//TerrainMirror.Outback's field, for the Testbed's mirrorcheck (see HeightProbe.fxh).
#define HEIGHT_PROBE_MIRRORED(p) OutbackHeight(p).Height
#include "HeightProbe.fxh"
