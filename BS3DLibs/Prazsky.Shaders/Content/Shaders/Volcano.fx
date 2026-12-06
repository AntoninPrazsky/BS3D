//The flank of an erupting volcano (#223): black basalt and heaped scoria raked by gullies, rivers of
//red-orange lava running down them and out past the arena, thin incandescent rivulets threading down the
//cone from its crater, and a lava lake in the crater itself. The cone stands off to one side with its
//crater against the sky; the lava fountains and the smoke plume over it are LavaFountain.fx and the drifting
//ash is Ash.fx, both drawn after this. Past the field's raised edge lies a landscape (#748): a scorched band, pasture
//and woods, a river and a village's fields, ranges and a dormant cone - "The country" below, its height and its
//surface, with the snags, woods and houses on it planted by VolcanoCountryPlanting.
//
//The machinery is the desert's and the mountain's: a camera-centred grid (360 a side, 32-bit indices - see
//CreateGridMesh) snapped to its cell so it does not swim, displaced in the vertex shader, its base normal by
//finite differences per vertex and a fine relief perturbing it per pixel. What is new here is that the GROUND
//IS THE LIGHT. Every other terrain shader in this project takes its whole radiance from the sun and the dome;
//this one adds an emissive band of its own - narrow, and that is deliberate. Red and orange balls hang over
//this scene, so the rivers are kept thin and hot rather than wide and warm, and what the flows throw back on
//the cluster is a capped point light (SceneLights, VolcanoLightStrength), not a tint over the frame.
//
//DRAWN FROM REFERENCES (#509), and every one of them said the same three things the first build had the other
//way round. (1) A lava flow is mostly DARK: a skin of chilled crust carried on the melt, the incandescence
//showing as a core down the middle of the channel and as thin cracks and streamlines - and the lines run
//ALONG the flow, because the melt shears downstream. The first build lit a honeycomb of cells over the whole
//width, which read as a giraffe's hide laid on the cone. (2) The flank of an erupting cone is black rock with
//a few thin glowing threads running down it from the crater, not a glowing web over the whole summit. (3)
//Cooled lava is GLASSY: black pahoehoe reflects the sky as a slate sheen, which is the only thing that tells
//a lava field from a heap of soot at night. The drawings are local renders (the design-references skill,
//C:\Users\panrd\AI\sd\out\509) and nothing of them is in this repository; docs/scenes.md "The volcano" has
//what each one settled.
//
//Shader Model 5.0, drawn in all three executables out of the one copy in Prazsky.Shaders.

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
float VolcanoTime;

//Radius of the platform footprint cut out of the terrain around the world origin, so the drain funnel below
//the island reads as a drain into a pit rather than a bowl in flat ground. The Game and the Testbed set this to
//the island's radius, the map editor while its island is shown (I); 0 cuts nothing.
float IslandHoleRadius;

//--- The massing -------------------------------------------------------------------------------------------

float VolcanoLevelY;
float ClearingRadius;
float ClearingTransition;

float2 ConeCenterXZ;
float ConeRadius;
float ConeHeight;
float ConeProfile;
float CraterRadius;
float CraterDepth;

//GullyCount arrives already ROUNDED TO AN INTEGER from the host, and it has to be: every bearing term below
//is a multiple of it, and only an integer multiple of atan2's angle closes seamlessly across the ±π seam. A
//fractional count would leave a straight scar running from the crater to the horizon along -X.
float GullyDepth;
float GullyCount;
float ScoriaRelief;

//--- The rivers --------------------------------------------------------------------------------------------

//Matched by MAX_RIVERS in SceneRenderer. Rivers are radial from the cone's axis: a bearing each, a reach
//each (how far down the flank the flow gets before its front stops), computed once by the host so the CPU
//side can put a moving point light on the same river the shader draws.
#define MAX_RIVERS 6
float RiverBearing[MAX_RIVERS];
float RiverReach[MAX_RIVERS];
int RiverCount;

float RiverWidth;
float RiverWander;
float RiverSpeed;
float HaloWidth;

float3 RockColor;
float3 RockColorLight;
float3 ScoriaColor;
float3 LavaHot;
float3 LavaCool;
float3 CrustColor;
float CrustGlow;
float CrackGlow;
float PlateSize;
float SheenStrength;
float RivuletStrength;
float FieldCrackStrength;

float AmbientStrength;
float HorizonHazeDistance;
float3 HazeTint;
float HazeStrength;
float2 WindDirection;

static const float TWO_PI = 6.2831853;

//--- The form's own figures ---------------------------------------------------------------------------------
//Constants and not config dials, the meadow's rosette rule: they say what SHAPE a thing is, and a designer
//turning one of them is redesigning the feature rather than tuning its look.

//A flow's open core, as a fraction of its half-width: nearly the whole channel just below the vent, pinched
//to a thread by the time the front is reached - the melt crusts over from the banks inwards as it runs.
static const float CORE_AT_VENT = 0.85;
static const float CORE_AT_FRONT = 0.22;

//The streamlines: stripes lying along the flow, STREAM_FREQUENCY radians of phase per world unit across it,
//their phase bent by a noise STREAM_STRETCH times longer along the flow than across it.
static const float STREAM_FREQUENCY = 2.2;
static const float STREAM_STRETCH = 12.0;

//The crust rafts a flow carries over its fixed bed of fissures (#554): the share of the channel that is crust
//(the rest is open leads), how much of a fissure still shows through a raft, and how brightly an open lead
//glows as a fraction of LavaCool.
static const float RAFT_COVER = 0.55;
static const float RAFT_SHOW = 0.2;
static const float LEAD_GLOW = 0.15;

//The rivulets on the cone. Sampled on a circle of this radius in noise space (seam-free round the axis - see
//Rivulets), so it is also roughly how many lines run down the whole cone divided by five; RIVULET_RADIAL is
//how fast a line wanders as it descends, per world unit.
static const float RIVULET_ANGULAR = 5.0;
static const float RIVULET_RADIAL = 0.011;
static const float RIVULET_WIDTH = 0.03;

//The glowing cracks in the lava field: world frequency of the line field, and a crack's half-width in world
//units - under a pixel from the play camera, which ContourLine turns into a dimmer line rather than a gap.
static const float FIELD_CRACK_SCALE = 0.045;
static const float FIELD_CRACK_HALF_WIDTH = 0.22;

//--- The country past the field (#748) ---------------------------------------------------------------------
//The owner, three times: the far side was "just a sort of lunar landscape", "there are no trees, mountains, rivers,
//human dwellings", "it now looks more like some alien planet". The references (C:\Users\panrd\AI\sd\out\748r2-zimage
//and 748r2-klein) all paint one gradient: the black field ends at a raised, ragged flow front, a band of scorched
//ground with dead trunks standing in it, then pasture, dark conifer belts, a river with pale gravel bars mirroring
//the dusk, a small village, and layered ridges with a second, dormant cone on the horizon. VolcanoCountry (C#)
//holds the same figures, solves the river's course and its levels, and TerrainMirror.Volcano mirrors the height
//below term for term; VolcanoCountryPlanting stands the snags, the woods and the village on it.

float FieldReach;
float FieldLobes;
float FrontHeight;
float LandRise;
float HillHeight;
float RidgeHeight;
float4 DormantCone;        //xy its axis, z its foot's radius, w its height
float RiverHalfWidth;
float2 VillageXZ;
float2 VillageRiver;       //the village's place along the river's course, and which bank it stands on (+1 or -1)

//The river's course (VolcanoCountry.RiverPath): xy a point, z the distance along the course to it, w the water's
//level there over VolcanoLevelY. Matched by VolcanoCountry.MAX_RIVER_POINTS.
#define MAX_RIVER_POINTS 28
float4 RiverPath[MAX_RIVER_POINTS];
int RiverPoints;

float3 PastureColor;
float3 PastureDry;
float3 ScorchedColor;
float3 AshColor;
float3 ForestFloorColor;
float3 HeathColor;
float3 ScreeColor;
float3 SoilColor;
float3 StubbleColor;
float3 CropColor;
float3 HedgeColor;
float3 GravelColor;
float3 LaneColor;
float3 WaterColor;
float WaterFire;

//What the air over the land is, away from the cone (VolcanoBackdrop.CountryHaze, stated every frame): the dome as it is
//drawn at the horizon, dimmed. The ash pall the field hazes into is the eruption's and thins away from it over PALL_THINS
//past the field's edge; hazed into the pall all the way out, the green hills went the brown of felt, where every reference
//turns its far ranges blue. Dimmed to well under half (VolcanoBackdrop.LAND_HAZE_SKY, #1164), because the scene is a night
//and its far ranges stand as dark slate against the sky. The land's plants are hazed into the same colour
//(PlantPass.DrawInWeather).
float3 LandHazeColor;

//The deck as the sky shader draws it over the dome, for the last fade (VolcanoFadeToSky, #1164). CloudOpacity and
//CloudShadowColor arrive with the rest of the deck (CloudField.ApplyTo, through the frame's ApplyClouds); CloudHorizonFade is
//CloudField.HORIZON_FADE, stated by VolcanoBackdrop at load. With no weather (the map editor's game sky off) the deck's gain
//is 0, and there is no lid.
float CloudOpacity;
float3 CloudShadowColor;
float CloudHorizonFade;

//The land's shape, VolcanoCountry's constants to the figure (see there for what each says): the field's edge, the
//front, the country's rise, hills and ridges, the dormant cone, the valley and the meanders, the woods, the fields.
static const float EDGE_F1 = 0.0017, EDGE_O1 = 3.1, EDGE_W1 = 1.4;
static const float EDGE_F2 = 0.0055, EDGE_O2 = 7.7, EDGE_W2 = 0.55;
static const float EDGE_F3 = 0.016, EDGE_O3 = 1.3, EDGE_W3 = 0.3;
static const float FRONT_LIP = 2.0, FRONT_FOOT = 5.0, LEVEE_HEIGHT = 1.1, LEVEE_RUN = 16.0;
static const float LAND_RAMP = 30.0, LAND_RISE_RUN = 600.0;
static const float HILLS_FROM = 40.0, HILLS_TO = 260.0, HILL_F1 = 0.0075, HILL_O1 = 1.3, HILL_F2 = 0.019, HILL_O2 = 5.1;
static const float RIDGES_FROM = 250.0, RIDGES_TO = 650.0, RIDGE_F1 = 0.0028, RIDGE_O1 = 9.4, RIDGE_F2 = 0.0071, RIDGE_O2 = 2.6;
static const float RIDGE_F3 = 0.018, RIDGE_O3 = 5.7, RIDGE_W3 = 0.12;
static const float DORMANT_SUMMIT = 0.1, DORMANT_PROFILE = 1.6, DORMANT_HOLLOW = 0.04;
static const float VALLEY_HALF = 80.0, VALLEY_WIDENING = 140.0, BANK_RUN = 9.0, GRAVEL_RISE = 0.8, FLOOD_SLOPE = 0.1;
static const float MEANDER_A1 = 20.0, MEANDER_K1 = 0.0273, MEANDER_P1 = 0.7;
static const float MEANDER_A2 = 7.0, MEANDER_K2 = 0.0661, MEANDER_P2 = 2.9;
static const float FOREST_F1 = 0.0062, FOREST_O1 = 4.4, FOREST_F2 = 0.019, FOREST_O2 = 1.9;
static const float FOREST_LOW = 0.04, FOREST_HIGH = 0.24, FOREST_FROM = 70.0, FOREST_RUN = 50.0;
static const float FOREST_RIVER_FROM = 16.0, FOREST_RIVER_TO = 44.0;
static const float FIELDS_REACH = 260.0, VILLAGE_CORE = 62.0;

//The pixels' own figures, which nothing on the CPU reads. Where the field's shading gives way to the land's, past the
//edge (the front's lower face is still the field's rubble; the land starts at its foot), and how ragged that line is:
//a noise of RAGGED_SIZE world units, RAGGED units either way, worked out only within RAGGED_BAND of the edge.
static const float LAND_FROM = 2.5, LAND_TO = 7.0;
static const float RAGGED = 4.0, RAGGED_BAND = 24.0;
//The scorched band before the front: char and ash out to between these, its far line broken by noise
static const float SCORCH_FROM = 26.0, SCORCH_TO = 70.0;
//How far past the field's edge the ash pall has thinned into the land's own air
static const float PALL_THINS = 220.0;
//How much of the far fade (FarField.fxh) a pixel may have before it is left to it: past this the ground is the sky behind
//it to within a hundredth, whatever is shaded there, so neither the field nor the land is
static const float SKY_TAKES_OVER = 0.99;
//The village's plots: a long side, a short side, the axis they are laid out along, and the lane along the river
static const float PLOT_LENGTH = 46.0, PLOT_DEPTH = 27.0;
static const float2 PLOT_AXIS = float2(0.94, 0.34);
static const float LANE_OFFSET = 44.0, LANE_HALF = 1.6, LANE_SPAN = 420.0;

#include "Volcano/Field.fxh"

#include "Volcano/Rivers.fxh"

//--- Vertex ------------------------------------------------------------------------------------------------

struct VolcanoVertexInput
{
    float4 Position : POSITION0;
};

struct VolcanoVertexOutput
{
    float4 Position : SV_POSITION;
    float3 WorldPosition : TEXCOORD0;
    float3 WorldNormal : TEXCOORD1;
    //The country (#748): how far past the field's edge, and the river's across and along - smooth at the grid's
    //scale, so interpolated they are exact enough, and the pixels pay no loop over the river's course
    float3 Country : TEXCOORD2;
};

VolcanoVertexOutput VolcanoVSImpl(VolcanoVertexInput input, uniform int scoriaOctaves)
{
    VolcanoVertexOutput output;

    float2 xz = input.Position.xz + OriginXZ;

    //The land's figures once, with their slopes (#748: see LandAt), and the height at the vertex from them exact
    LandSlopes slopes;
    Land figures = LandAt(xz, slopes);
    output.Country = float3(figures.Outside, figures.River.x, figures.River.y);
    float height = HeightOf(xz, figures, scoriaOctaves);

    //Base normal per vertex, as on the mountain and for the same reason: a per-pixel finite-difference
    //normal on this much distant, steep ground aliases into shimmer, and the per-pixel relief below carries
    //the near detail anyway. The neighbours take the land's figures carried to them.
    float e = 2.0;
    float2 xa = xz + float2(e, 0.0);
    float2 xb = xz + float2(0.0, e);
    float hx = HeightOf(xa, Carried(figures, slopes, float2(e, 0.0), xa), scoriaOctaves);
    float hz = HeightOf(xb, Carried(figures, slopes, float2(0.0, e), xb), scoriaOctaves);
    output.WorldNormal = normalize(float3(-(hx - height) / e, 1.0, -(hz - height) / e));

    float3 worldPosition = float3(xz.x, height, xz.y);
    output.WorldPosition = worldPosition;
    output.Position = mul(mul(float4(worldPosition, 1.0), View), Projection);

    return output;
}

//The reduced vertex program (#540) takes the scoria in two octaves rather than four, three times a vertex: the grid is
//129 600 vertices (66 049 at the reduced grid, VOLCANO_GRID_N_REDUCED), and the finest two octaves of a relief whose
//coarsest wavelength is 26 units are finer than the reduced grid's own cell resolves.
VolcanoVertexOutput VolcanoVS(VolcanoVertexInput input) { return VolcanoVSImpl(input, 4); }
VolcanoVertexOutput VolcanoVSReduced(VolcanoVertexInput input) { return VolcanoVSImpl(input, 2); }

#include "Volcano/Surface.fxh"

//THE CUTS (#1097): the island's hole and the far ring's inner square. A program that may discard writes its depth after
//it has run, so while it writes depth nothing in its own draw is rejected early. Where the scene supersamples (High and
//Ultra) the camera grid's depth is laid first by the cuts alone (VolcanoDepth, below) and this program then shades the
//whole flank on it, writing none; the far ring and every tier below are one pass with the cutting program, as they
//always were (TerrainGridCache says why, VolcanoBackdrop why the ring is).
//The cutting entry points and the depth twins call this themselves, before anything else: written that way both
//profiles compile a cutting program to the instructions it had before the cuts had a name
//(docs/rendering/opengl-es.md).
//⚠ Every clip() of this ground belongs in here. One its program makes anywhere else, which the depth twin does
//not, leaves the twin's depth where no colour is written: on High and Ultra a hole, through which whatever was drawn
//before the ground shows (TerrainDepthTwinSourceTests fails on it). Below those tiers nothing would show it.
void VolcanoCuts(float2 xz)
{
    //Cut the island's footprint out of the terrain (see IslandHoleRadius). 0 (no island drawn) keeps it all.
    clip(length(xz) - IslandHoleRadius);
    FarRingClip(xz);
}

float4 VolcanoSurface(VolcanoVertexOutput input, uniform bool fullDetail)
{
    float3 worldPosition = input.WorldPosition;

    float footprint = length(fwidth(worldPosition.xz));
    float3 baseNormal = normalize(input.WorldNormal);


    //Where the field gives way to the land past it (#748): the distance past the field's edge off the vertex shader,
    //made ragged per pixel near the edge (a flow's margin is broken blocks, not a curve). The front's face is the
    //field's rubble down to about its foot; the land's own ground starts there.
    float outside = input.Country.x;
    [branch]
    if (abs(outside) < RAGGED_BAND)
        outside += RAGGED * (GradientNoise2(worldPosition.xz * 0.21 + 2.7) + 0.5 * GradientNoise2(worldPosition.xz * 0.63 + 6.1));
    float landShare = smoothstep(LAND_FROM, LAND_TO, outside);
    float rubble = smoothstep(-7.0, -2.0, outside) * (1.0 - landShare);

    //A fine relief so the near scoria reads as broken clinker rather than as a smooth floor. Combed, because
    //isotropic noise has no grain and reads as gravel (the savanna's #117 lesson) - and the grain runs ACROSS
    //the way the flow that laid it was moving, which is how pahoehoe folds into ropes. Until #509 it ran
    //downhill, which the sheen then drew as a brushed-metal field of streaks converging on the cone.
    //The reduced program (#540) has none: the combed fBm and the derivative normal behind it were 0.5 ms of the APU's Low
    //frame, and at 1600×900 the ropes it draws are a few pixels wide beyond the island's own edge.
    //The field's alone since #748, faded out across the front so the derivative below meets no step: the land past it
    //tilts its light by a grain of its own (CountrySurface).
    float relief = 0.0;
    if (fullDetail)
    {
        [branch]
        if (landShare < 1.0 && Shaded(worldPosition))
        {
            //Across the bearing from the cone: Fbm2Combed normalises the direction itself
            float2 fromCone = worldPosition.xz - ConeCenterXZ;
            relief = Fbm2Combed(worldPosition.xz * 0.55, float2(-fromCone.y, fromCone.x), 1.8, 4, footprint * 0.55) * 0.5 * (1.0 - landShare);
        }
    }
    float3 normal = fullDetail ? PerturbNormalFromHeight(baseNormal, worldPosition, relief) : baseNormal;

    //--- Lighting ----------------------------------------------------------------------------------------
    float sunlight = CloudSunlight(worldPosition, SunDirection);

    //The sun's cast shadows (#471), into the same sunlight factor the clouds dim, so everything read off it
    //is shadowed at once. What casts here: the island and the gun on the flank.
    [branch]
    if (ShadowStrength > 0.0)
        sunlight *= SunShadow(worldPosition, baseNormal, SunDirection);

    //The field and the land, each behind a data branch on where the pixel stands: a pixel of the field pays nothing
    //for the land past it, and one of the land nothing for the flows, the cracks and the sheen it has none of. ⚠ What
    //either needs it works out itself from the interpolants (FieldSurface, CountrySurface): every value the land's branch
    //takes in is held live through the field's, which is this program's register peak, and the pass is occupancy-bound
    float3 color = 0.0;
    [branch]
    if (landShare < 1.0 && Shaded(worldPosition))
        color = FieldSurface(input, footprint, normal, relief, sunlight, rubble, fullDetail);
    [branch]
    if (landShare > 0.0 && Shaded(worldPosition))
        color = lerp(color, CountrySurface(input, footprint, sunlight), landShare);

    //Haze, and it is the dome's horizon TINTED DOWN rather than the horizon itself. Every other terrain
    //scene here stands under a sky whose horizon is roughly its own ground's tone, so lerping to it is
    //aerial perspective; black basalt under a cream horizon at the desert's haze distance came out as a
    //SAND DUNE, cone and all. An ash pall is what is actually in this air.
    //Past the field's edge the pall thins into the land's own air (#748), over PALL_THINS: see LandHazeColor.
    float3 hazeColor = HorizonColor * HazeTint;
    hazeColor = lerp(hazeColor, LandHazeColor, landShare * smoothstep(0.0, PALL_THINS, input.Country.x));

    float haze = saturate(length(CameraPosition - worldPosition) / HorizonHazeDistance);
    color = lerp(color, hazeColor, haze * haze * HazeStrength);

    return float4(VolcanoFadeToSky(color, worldPosition), 1.0);
}

//Two programs from one body, the idiom Forest.fx established (#298). "Volcano" is the authored flank;
//"VolcanoReduced" is the same flank without its two kinds of hairline off the flows - the rivulets down the
//cone and the cracks in the field - which arrived together in #509 and are given up together, because a lone
//reduction buys nothing on a pass that is occupancy-bound (SceneRenderer.SceneDetail). What the scene is made
//of stays on every tier: the massing, the flows with their crust and streamlines, the crater's lake, the
//sheen and the haze.
//
//#540 took the reduced program further, because the volcano was the one scene still missing Low's budget on the
//APU and the layers #540 separated said it was the flank and nothing else (the plume, the jets, the blaze and
//the ash measured at nothing): the fine relief and its derivative normal, an octave of the rock's
//patches, the noise in each flow's front (FrontLobes) and two octaves of the scoria in the vertex program, over a
//coarser grid (SceneRenderer.VOLCANO_GRID_N_REDUCED). Measured paired in the Testbed at Low's settings, the play
//pose over Caldera: 14.89 -> 11.82 ms, cheaper in every one of 40 cycles.
float4 VolcanoPS(VolcanoVertexOutput input) : COLOR
{
    VolcanoCuts(input.WorldPosition.xz);
    return VolcanoSurface(input, true);
}

float4 VolcanoReducedPS(VolcanoVertexOutput input) : COLOR
{
    VolcanoCuts(input.WorldPosition.xz);
    return VolcanoSurface(input, false);
}

technique Volcano
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL VolcanoVS();
        PixelShader = compile PS_SHADERMODEL VolcanoPS();
    }
};

//Medium's (#1037): the authored pixel program over Low's geometry - the reduced vertex program on the reduced grid
//(VolcanoBackdrop.SelectProgram). Since #748 the vertex program works out the land's figures and three heights a vertex,
//and on the reference APU Medium paid 5.9 ms for it; the scoria's finest two octaves are finer than the reduced grid's
//cell, and the pixels' own relief carries the near flank's grain.
technique VolcanoMedium
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL VolcanoVSReduced();
        PixelShader = compile PS_SHADERMODEL VolcanoPS();
    }
};

technique VolcanoReduced
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL VolcanoVSReduced();
        PixelShader = compile PS_SHADERMODEL VolcanoReducedPS();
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
float4 VolcanoGroundDepthPS(VolcanoVertexOutput input) : COLOR
{
    VolcanoCuts(input.WorldPosition.xz);
    return 0.0;
}

//The one depth twin the flank needs: the tiers that supersample draw the authored program (Volcano), Medium and Low
//(VolcanoMedium, VolcanoReduced) do not supersample, and the ring (VolcanoReduced) is drawn once (VolcanoBackdrop).
technique VolcanoDepth
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL VolcanoVS();
        PixelShader = compile PS_SHADERMODEL VolcanoGroundDepthPS();
    }
};
#endif

//--- The height probe (#590) ----------------------------------------------------------------------------

//TerrainMirror.Volcano's field for the Testbed's mirrorcheck (see HeightProbe.fxh): the massing without the
//scoria, which that mirror leaves out by design - no octaves is exactly that - and, beside it, the full
//program's four-octave ground the vertex shader actually displaces by, so the check can say how far the
//omission puts the mirror off the drawn surface as well.
#define HEIGHT_PROBE_MIRRORED(p) TerrainHeight(p, 0)
#define HEIGHT_PROBE_DRAWN(p) TerrainHeight(p, 4)
#include "HeightProbe.fxh"
