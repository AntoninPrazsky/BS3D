//Draws a flowering meadow: lush green rolling hills scattered with wildflowers, a clearing the arena sits
//in with the hills rolling up in the distance. Sixth scene variant (NumPad2 cycles ... -> meadow). The
//look is the Windows XP "Bliss" hill - smooth vivid green under a blue sky - and the motion is the wind:
//bands of it comb through the grass, while the shared cloud shadows drift over the whole field. The
//round stone island stays as the platform standing in the meadow.
//
//Real geometry like the desert and the mountains - a camera-centred grid (shared CreateGridMesh on the C#
//side) displaced by a smooth rolling field, low around the arena and rising into hills with distance, its
//normal taken by finite differences. Drawn in both executables. Shader Model 5.0, and 3.0 for OpenGL ES (ShaderTarget.fxh).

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
float3 SunDirection;
float3 SunColor;
float3 ZenithColor;
float3 HorizonColor;

float2 OriginXZ;

//Radius of the platform footprint cut out of the terrain around the world origin, so the drain funnel below
//the island reads as a drain into a pit rather than a bowl in flat ground (the flat clearing otherwise slices
//across the funnel just below its rim, hiding its depth and swallowing the balls falling through). The Game
//and the Testbed set this to the island's radius, the map editor while its island is shown (I); 0 cuts nothing.
float IslandHoleRadius;

float MeadowLevelY;
float HillHeight;
float ClearingRadius;
float ClearingTransition;
float ClearingRelief;

float MeadowTime;
float2 WindDirection;

//Grass (linear) and the darker green it varies towards in patches, how much sky fills the flats, and the
//distance over which the field melts into the skyline
float3 GrassColor;
float3 GrassColorDark;
float AmbientStrength;
float HorizonHazeDistance;

//Wind combing the grass: how fast the bright/dark bands travel, how far apart they are, how deep they cut
float WindRippleSpeed;
float WindRippleFrequency;
float WindRippleStrength;

//Fine grass texture (a normal-tilting height field), its amplitude and blades-per-world-unit
float GrassReliefStrength;
float GrassReliefFrequency;

//The shade map (#1340, MeadowShadeMap): x how much of the sky the ground sees past what is planted round it (a pool at
//the foot of every trunk, shrub, bale, boulder and fence, a wider one under an old tree's crown), y how much of the sun
//the old trees' crowns let through, their shadows as ellipses where the dome's sun throws them. High and Ultra only:
//ShadeFrame is all zero below them and the field's programs skip the tap behind a branch on it.
Texture2D ShadeMap;
sampler ShadeLinear = sampler_state
{
    Texture = <ShadeMap>;
    MinFilter = LINEAR;
    MagFilter = LINEAR;
    MipFilter = LINEAR;
    AddressU = CLAMP;
    AddressV = CLAMP;
};
float4 ShadeFrame;           //xy the world XZ of the map's corner, z one over its width in world units (0: no map), w a texel's

//The sward (#1340, MeadowBlades): x how much darker the ground is between the blades standing near the lens at the most (0
//where none is drawn: below High, and on OpenGL ES, which has no blades), y how far from the lens they end, z how far the
//first ring keeps all its blades
float4 BladeSward;
//The flowers standing up (#1340, MeadowFlowers): x 1 while they are drawn (Medium, High and Ultra; on OpenGL ES never), y how far
//from the lens one stands whole, z where its head lies down on its paint, which the field draws only from there out, and w
//where it is gone
float4 FlowerStand;

//How much of a pool's share of the sky also comes off the sun. A thing standing on the grass hides the low sky all round
//its foot, and in full sun the dome's light is the lesser part of what the grass shows: taken off the dome alone, the
//pool was there in a cloud's shadow and all but gone in the sun.
static const float SHADE_POOL_SUN = 0.45;

//THE GRASS AS A MATERIAL (#281). The relief above is the same bump-and-matte recipe the mountain's rock and
//the island's stone use, which is why the field read as green stone: nothing in it said "blades". What does,
//read off real meadows (references rendered for #281): clumps of slightly different greens in soft patches (no
//dark seams between them since #944), light dry tips over dark hollows, broad drier patches, a velvety sheen where the field is seen
//edge-on, and blades that glow when the sun is behind them.
float3 GrassTipColor;        //the light, drier colour a blade's tip takes, linear
float GrassTipStrength;      //how far tips lighten and hollows darken, 0..1
float GrassClumpSize;        //world units across one clump
float GrassClumpStrength;    //how much clumps and their patches differ in shade, 0..1
float GrassDryPatchStrength; //how far the broad dry patches pull towards yellow-green, 0..1
float GrassSheenStrength;    //the velvet: light the field gives back where it is seen edge-on
float GrassTranslucency;     //the glow of blades with the sun behind them

//Wildflowers: how many of the grid cells carry one, how far apart the cells are, and the flower size
float FlowerDensity;
float FlowerSpacing;
float FlowerSize;

//The footpath (#609): its bearing out of the clearing, its trodden width and its wander. MeadowPath.cs is the CPU
//copy of PathLateral - change the one and the other has to follow.
float PathBearing;
float PathWidth;
float PathMeander;
static const float PATH_START = 0.72;                    //MeadowPath.START
static const float3 PATH_DIRT = float3(0.20, 0.155, 0.10);
static const float3 PATH_VERGE = float3(0.16, 0.20, 0.07);
static const float PATH_RAGGED = 0.35;                    //how far the noise moves the path's edges, world units

//The brook (#609): MeadowPath.BrookLateral is its CPU copy
float BrookBearing;
float BrookWidth;
float BrookMeander;
static const float BROOK_START = 0.72;                    //MeadowPath.BROOK_START
static const float3 POND_BODY = float3(0.035, 0.05, 0.045);   //the pond water's own dark body (the brook's is BROOK_BODY)

//The pond the brook runs into and the knoll the footpath climbs to its old tree (#609's third round). The owner: the
//brook "ends abruptly in the middle of the meadow ... it should flow into something, a pond for example", and "a path
//leads somewhere, to a tree or a small hill". Both stand where the two lines used to stop short in the grass
//(MeadowPath.PondCentre and PathEnd). PondLevel is the height the ground lies at round the pond
//(MeadowSceneConfig.PondLevelY), and the terrace below holds it there so the water lies level.
float2 PondCentre;
float PondRadius;
float PondLevel;
float2 KnollCentre;
float KnollRadius;
float KnollHeight;
//The terrace the pond lies on (#1405), a spur of the brook's hill run in towards the arena: MeadowTerrace is the CPU copy
//and says why. TerraceAxis is the way it runs from the pond's centre
float2 TerraceAxis;
static const float TERRACE_HALF = 19.0;                   //MeadowTerrace's own, all of them
static const float TERRACE_FALL = 16.0;
static const float TERRACE_FALL_OUT = 20.0;
static const float TERRACE_LENGTH = 95.0;
static const float TERRACE_RISE_FROM = 13.0;
static const float TERRACE_EASE = 8.0;
static const float TERRACE_SLOPE = 0.05;
static const float TERRACE_BRIM = 1.13;
static const float TERRACE_BRIM_RUN = 9.0;
static const float TERRACE_ROUND = 2.0;
static const float POND_SHELF = 3.0;                      //MeadowCarve.POND_SHELF: how far in from the shore the shallow shelf reaches
static const float3 POND_SHALLOW_BED = float3(0.075, 0.07, 0.035);
//The cut's bare earth, lit and in its darker layers, and how fast the water's body hides the bed: per world unit of the
//light's path through it, which is the depth over the view's steepness (#892). The brook runs clear (#979): its shallow
//bed shows and only its deeper middle and the grazing view darken, into a green body of its own; the pond, still and
//silted, is as murky and as dark as all the water was.
static const float3 CUT_EARTH = float3(0.12, 0.08, 0.045);
static const float3 CUT_EARTH_DARK = float3(0.045, 0.032, 0.02);
static const float BROOK_MURK = 0.6;
static const float POND_MURK = 1.8;
static const float3 BROOK_BODY = float3(0.05, 0.085, 0.06);
//The brook's bed (#979): sand with pebbles in it, one to a cell this many world units across where a cell has one, and
//their colours dry
static const float PEBBLE_SPACING = 0.22;
static const float3 PEBBLE = float3(0.24, 0.21, 0.16);
static const float3 BED_SAND = float3(0.13, 0.11, 0.075);
//Its water's fall (#979): what slope along the brook (height over distance) begins and completes its running fast and
//white, and the white of its foam
static const float BROOK_FAST_FROM = 0.08;
static const float BROOK_FAST_AT = 0.45;
static const float3 FOAM = float3(0.75, 0.78, 0.76);
//The brook's gravel margin, its pale stones and its dark, and how much of the sky its swale takes away from the ground in it
//(the pond's crater takes 0.25)
static const float3 GRAVEL = float3(0.2, 0.18, 0.14);
static const float3 GRAVEL_DARK = float3(0.075, 0.065, 0.05);
static const float BROOK_OCCLUSION = 0.3;
static const float LILY_SPACING = 1.5;                    //one pad a cell, world units
static const float3 LILY_PAD = float3(0.03, 0.085, 0.018);
static const float3 LILY_FLOWER = float3(0.92, 0.9, 0.86);
//The ground under the old tree at the path's end: trodden bare round its foot, worn round that (world units)
static const float TREE_BARE = 4.8;
static const float TREE_WORN = 9.5;

#include "Meadow/Field.fxh"

struct MeadowVertexInput
{
    float4 Position : POSITION0;
};

//The camera grid's: the field uncut, so what it hands down about the cut is NO_CUT, the same on every vertex
struct MeadowVertexOutput
{
    float4 Position : SV_POSITION;
    float3 WorldPosition : TEXCOORD0;
    float3 WorldNormal : TEXCOORD1;
    nointerpolation float4 Carve : TEXCOORD2;
};

//The patch's (#892), with the cut: x how far under the field, y how far under the water (negative over it), z how much of
//the sun the groove lets in, w 1 where the cut is the brook's. The camera grid hands down NO_CUT through the same slot
//(MeadowVertexOutput, flat: the constant arrives exactly), and its programs read it as the patch's do. ⚠ That is
//deliberate and measured: the programs of this scene are full-screen passes whose cost follows how the GPU compiler
//allocates them, and with NO_CUT a literal in them (all of the cut's arithmetic folded away, 0.4 ms of play gone with
//it) the grid's program came out 64 registers against the 71 of the one before the cut, and 0.4 ms DEARER at 4K on the
//RX 6900 XT in the Game's play (#924). Count the registers of an edit to this body (docs/scenes/meadow.md) before
//believing that a smaller program is a cheaper one.
struct CarvedVertexOutput
{
    float4 Position : SV_POSITION;
    float3 WorldPosition : TEXCOORD0;
    float3 WorldNormal : TEXCOORD1;
    float4 Carve : TEXCOORD2;
};

static const float4 NO_CUT = float4(0.0, -1e4, 1.0, 0.0);

//The camera grid: the field, uncut - it has a hole where the patch draws the cut (MeadowField)
MeadowVertexOutput MeadowVS(MeadowVertexInput input)
{
    MeadowVertexOutput output;

    float2 xz = input.Position.xz + OriginXZ;
    float h = GroundHeight(xz);
    output.WorldNormal = GroundNormal(xz, h);
    output.Carve = NO_CUT;

    float3 worldPosition = float3(xz.x, h, xz.y);
    output.WorldPosition = worldPosition;
    output.Position = mul(mul(float4(worldPosition, 1.0), View), Projection);

    return output;
}

//The patch's vertex (MeadowPatch.cs, GroundVertex): where it stands in the brook's coordinates - distance out along the
//brook in Rows, lateral off its centreline in Sides - at its own spacing (x) and at two, four and eight times it (y, z, w)
struct PatchVertexInput
{
    float4 Rows : POSITION0;
    float4 Sides : TEXCOORD0;
};

//MeadowPatchGeometry.LOD_ROWS_FROM, LOD_COLUMNS_FROM: where the patch's rows, and its columns, start to coarsen
static const float LOD_ROWS_FROM = 14.0;
static const float LOD_COLUMNS_FROM = 22.0;

//How far under the camera grid the patch lies where both are drawn, near and per unit of distance (MeadowCarvedVS)
static const float PATCH_SINK = 0.02;
static const float PATCH_SINK_PER_UNIT = 0.0003;

//A patch vertex's place at continuous level `level`: one level slid into the next, so a vertex reaches its coarser place
//smoothly and lands on another vertex, whose triangles with it close to nothing
float PatchLevel(float4 places, float level)
{
    float at = lerp(places.x, places.y, saturate(level));
    at = lerp(at, places.z, saturate(level - 1.0));
    return lerp(at, places.w, saturate(level - 2.0));
}

//The patch (#892): the brook's swale and the pond's crater, on a mesh fixed to the world, fine enough across the brook to
//hold its margin and step near the lens and coarser with distance (MeadowPatchGeometry's notes): how far it has coarsened is read off
//the vertex's own finest place, so a vertex shared by two triangles lands in the same place for both and the mesh never opens
CarvedVertexOutput MeadowCarvedVS(PatchVertexInput input)
{
    CarvedVertexOutput output;

    float2 finest = BrookPointAt(input.Rows.x, input.Sides.x);
    float range = distance(CameraPosition, float3(finest.x, GroundHeight(finest), finest.y));
    float2 xz = BrookPointAt(PatchLevel(input.Rows, clamp(log2(range / LOD_ROWS_FROM), 0.0, 3.0)),
        PatchLevel(input.Sides, clamp(log2(range / LOD_COLUMNS_FROM), 0.0, 3.0)));
    float field, water, brook;
    float h = CarvedHeight(xz, field, water, brook);
    float weight = PatchWeight(xz);

    //The cut's own normal, by central differences a tenth of a unit across: the camera grid's two units would round a
    //groove a quarter of a unit wide into a ditch
    float3 normal = float3(0.0, 1.0, 0.0);
    [branch]
    if (weight > 0.0)
    {
        float e = 0.1;
        float hx = TerrainHeight(xz + float2(e, 0.0)) - TerrainHeight(xz - float2(e, 0.0));
        float hz = TerrainHeight(xz + float2(0.0, e)) - TerrainHeight(xz - float2(0.0, e));
        normal = normalize(float3(-hx / (2.0 * e), 1.0, -hz / (2.0 * e)));
    }

    //Towards the grid's hole the patch becomes the grid: its triangles' height and its normal's formula, so where the two
    //overlap they are two copies of one surface and not two surfaces fighting for the depth. And past the hole's edge, where
    //the grid is drawn too, the patch lies a hair under it (PATCH_SINK, more with distance for the depth buffer's coarser
    //steps): the grid is drawn first, so the early depth test throws the patch's pixels away there instead of shading the
    //same field a second time over the band the patch overlaps the grid by - up to a block wide (MeadowPatchGeometry).
    [branch]
    if (weight < 1.0)
    {
        float ground = GroundHeight(xz);
        h = lerp(CoarseGridHeight(xz), h, weight) - (1.0 - weight) * (PATCH_SINK + PATCH_SINK_PER_UNIT * range);
        normal = normalize(lerp(GroundNormal(xz, ground), normal, weight));
    }

    float3 worldPosition = float3(xz.x, h, xz.y);
    output.WorldPosition = worldPosition;
    output.WorldNormal = normal;
    output.Position = mul(mul(float4(worldPosition, 1.0), View), Projection);
    //The swale's shade on the sun, lifting at the mouth as the water's does (#970)
    float sun = 1.0;
    [branch]
    if (brook > 0.5)
    {
        float bearing;
        sun = MouthGrooveSun(GrooveSun(xz, h), PondShore(xz, bearing));
    }
    output.Carve = float4(max(field - h, 0.0) * weight, water - h, sun, brook);

    return output;
}

#include "Meadow/Surface.fxh"

//Two programs from one body (#281), the forest's pattern. "Meadow" is the authored field; "MeadowReduced" is the
//same field without the near-field terms that cost the most — the clump patches, the blade strokes and, since #1028, the
//blades' relief, with the cut's banks plain —
//and keeps everything that is arithmetic on values already computed (the tips, the dry patches, the velvet and
//the glow). SceneRenderer.SceneDetail picks; the Game's Low tier takes the reduced one. Each comes twice since #892:
//over the camera grid (and the far ring, which takes "MeadowReduced"), with the hole the cut is drawn in, and over the
//patch that draws the cut.
float4 MeadowPS(MeadowVertexOutput input) : COLOR { return MeadowField(input.WorldPosition, input.WorldNormal, input.Carve, true, true); }
float4 MeadowReducedPS(MeadowVertexOutput input) : COLOR { return MeadowField(input.WorldPosition, input.WorldNormal, input.Carve, false, true); }
float4 MeadowCarvedPS(CarvedVertexOutput input) : COLOR { return MeadowField(input.WorldPosition, input.WorldNormal, input.Carve, true, false); }
float4 MeadowCarvedReducedPS(CarvedVertexOutput input) : COLOR { return MeadowField(input.WorldPosition, input.WorldNormal, input.Carve, false, false); }

//The bed under the water (#892): the patch's triangles wholly under it (MeadowPatchGeometry.BED_UNDER), which the field's
//program shades as silt only after working out the flowers, the clumps and the blades and throwing them away - so this is
//that silt and its light alone, the same figures: wet-darkened, occluded by depth, in the groove's sun, hazed and faded.
//The water over it shows how much of it.
float4 MeadowBedPS(CarvedVertexOutput input) : COLOR
{
    float3 worldPosition = input.WorldPosition;
    float3 normal = normalize(input.WorldNormal);

    float sunlight = CloudSunlight(worldPosition, SunDirection) * input.Carve.z;
    [branch]
    if (ShadowStrength > 0.0)
        sunlight *= SunShadow(worldPosition, normal, SunDirection);

    float clods = GradientNoise2(worldPosition.xz * 3.1 + worldPosition.y * 2.3);
    float3 silt = POND_SHALLOW_BED * (0.85 + 0.3 * clods) * 0.55;

    //The brook's is pebbles (#979), wetted as the silt is
    float footprint = length(fwidth(worldPosition.xz));
    [branch]
    if (input.Carve.w > 0.0)
        silt = lerp(silt, BrookPebbles(worldPosition.xz, footprint, clods) * 0.55, input.Carve.w);

    float3 skyAmbient = lerp(HorizonColor, ZenithColor, saturate(normal.y * 0.5 + 0.5));
    float occlusion = 1.0 - saturate(input.Carve.x / 1.6) * lerp(0.25, BROOK_OCCLUSION, input.Carve.w);
    float3 color = silt * (skyAmbient * AmbientStrength * occlusion + SunColor * saturate(dot(normal, SunDirection)) * sunlight);

    float haze = saturate(distance(CameraPosition, worldPosition) / HorizonHazeDistance);
    color = lerp(color, HorizonColor, haze * haze);
    return float4(FarFadeToSky(color, worldPosition), 1.0);
}

#include "Meadow/Water.fxh"

//The grass standing up (#1340): blades near the lens on High and Ultra, which the phone's tiers never draw
#if !OPENGL
#include "Meadow/Blades.fxh"
#include "Meadow/Flowers.fxh"
#include "Meadow/Butterflies.fxh"
#include "Meadow/Dragonflies.fxh"
#include "Meadow/Bees.fxh"
#include "Meadow/InsectDetail.fxh"
#endif

technique Meadow
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MeadowVS();
        PixelShader = compile PS_SHADERMODEL MeadowPS();
    }
};

technique MeadowReduced
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MeadowVS();
        PixelShader = compile PS_SHADERMODEL MeadowReducedPS();
    }
};

technique MeadowCarved
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MeadowCarvedVS();
        PixelShader = compile PS_SHADERMODEL MeadowCarvedPS();
    }
};

technique MeadowCarvedReduced
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MeadowCarvedVS();
        PixelShader = compile PS_SHADERMODEL MeadowCarvedReducedPS();
    }
};


//The patch's depth alone (#924): the same vertex program as the field's, so the depth it lays is the one the field's pass tests
//against, bit for bit, and the field's pass shades each pixel once
float4 MeadowDepthPS(CarvedVertexOutput input) : COLOR { return 0.0; }

technique MeadowCarvedDepth
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MeadowCarvedVS();
        PixelShader = compile PS_SHADERMODEL MeadowDepthPS();
    }
};

technique MeadowBed
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MeadowCarvedVS();
        PixelShader = compile PS_SHADERMODEL MeadowBedPS();
    }
};

technique MeadowWater
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MeadowWaterVS();
        PixelShader = compile PS_SHADERMODEL MeadowWaterPS();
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
float4 MeadowGroundDepthPS(MeadowVertexOutput input) : COLOR
{
    MeadowCuts(input.WorldPosition.xz, abs(BrookLateral(input.WorldPosition.xz)));
    return 0.0;
}

technique MeadowDepth
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MeadowVS();
        PixelShader = compile PS_SHADERMODEL MeadowGroundDepthPS();
    }
};

technique MeadowReducedDepth
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MeadowVS();
        PixelShader = compile PS_SHADERMODEL MeadowGroundDepthPS();
    }
};
#endif

//--- The height probe (#590) ----------------------------------------------------------------------------

//TerrainMirror.Meadow's field, for the Testbed's mirrorcheck (see HeightProbe.fxh).
#define HEIGHT_PROBE_MIRRORED(p) TerrainHeight(p)
#include "HeightProbe.fxh"
