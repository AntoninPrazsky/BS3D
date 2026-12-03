//Draws the tropical island beach (#244): a ring of white-gold sand the arena and its palms stand on,
//moss-capped rocks strung along the waterline, and a calm turquoise lagoon beyond it that the island's
//own green shore ridge closes all round — the arena stands in the middle of a tropical island's lagoon
//rather than on an open sea. The lagoon's water itself is Sea.fx unchanged, drawn over this terrain by
//DrawTropicalWater; this shader is the land alone.
//
//The land is ONE RADIAL PROFILE keyed on the distance to the waterline rather than the distance to the
//island, and that is the whole of its shape: flat dry sand at the island's foot slopes down through the
//waterline (where the profile crosses the water level BY CONSTRUCTION — two hermite ramps meeting at
//the coast radius, so the waterline and the coast are the same line and cannot drift), carries on to
//the lagoon bed (seen through the shallows since #968, lost in the lagoon's colour past them), and rises past its own wiggling radius into the far shore
//ridge. The waterline is a mean radius wobbled by sine octaves of BEARING — integer multipliers, so
//the wobble is continuous round the full circle and the coast breaks into bays and headlands instead
//of reading as the circle it is.
//
//TWO THINGS THE HEIGHT FIELD DELIBERATELY IS NOT:
//
//  1. On the beach it is SINES AND HERMITE RAMPS ONLY, no gradient noise. The C# TerrainMirror.Tropical mirrors it
//     exactly to plant the palms and the rocks on the ground this shader draws, the same contract TerrainMirror.Savanna
//     holds; the far shore's hills (#1218) do read noise, the one the CPU rolls bit for bit (ShaderMath.Noise).
//  2. The far ridge is RINGED, not a horizon of hills — and it carries ONE CHANNEL through it, carved
//     by a cosine bump of the bearing, where the open sea reaches the horizon. A closed ring reads as
//     a crater lake; the channel is what says the lagoon belongs to an island in an ocean.
//
//Shader Model 5.0, built out of this one directory by all three executables. It borrows the scene
//toolkit: the sky is the current dome's two-colour gradient in linear radiance, every procedural
//feature band-limits against the pixel footprint, and the cloud shadow is the one shared field in
//Clouds.fxh (with no deck pushed, or one CloudField.SuppressOn zeroed, CloudSunlight is a flat 1.0).

#include "ShaderTarget.fxh"

#include "Clouds.fxh"
//The sun's cast shadows (#469, in this scene since #471): SceneRenderer renders the map before the scene
//pass and this reads it. See Shadows.fxh for what casts and what a receiver owes.
#include "Shadows.fxh"

//The shared noise library: gradient noise for the sand's patches, the hills and their crowns, combed fBm
//for the sand's wind ripple. Its hashes are the sine-free ones and its gradient noise fades
//quintically, which matters here for the same reason it matters in the desert — these fields end up
//driving a normal, and the cubic fade's discontinuous second derivative shows as faint lattice
//creases the moment it does.
#include "Noise.fxh"

float4x4 View;
float4x4 Projection;

float3 CameraPosition;

#include "FarField.fxh"

//Towards the sun, and the sun's own radiance (tinted by the dome)
float3 SunDirection;
float3 SunColor;

//The current dome's gradient in LINEAR radiance — zenith overhead, horizon at the skyline
float3 ZenithColor;
float3 HorizonColor;

//Where the flat grid is pinned this frame (camera XZ snapped to a cell), so the terrain sits still in
//the world while the mesh slides under it
float2 OriginXZ;

//Radius of the island's footprint cut out of the terrain around the world origin. 0 with no island
//drawn (the map editor's I off).
float IslandHoleRadius;

#include "TropicalTerrain.fxh"

//Reflectances, all LINEAR radiance. The sand runs between warm white-gold and the paler shell debris
//the surf bands; the ridge's jungle between a deep green and a drier, sun-bleached one.
float3 SandColor;
float3 SandColorPale;
float3 VegetationColor;
float3 VegetationDry;

//How strongly the wind combs the far canopy in travelling bands, and the sand's ripple, which tilts the normal.
float CanopyWindStrength;
float SandRelief;

//How much of the sky's hemisphere light fills the flats
float AmbientStrength;

//The wind, a direction in the XZ plane: it combs the canopy and lays the sand's ripple downwind.
float2 WindDirection;

//The air (#1218): AirDistance is its length, over which a surface gives up 1 - 1/e of its light to it. HorizonHazeDistance is
//where the last fade to the drawn sky begins (FarField.cs reads it back), and the plants' haze (PlantPass).
float AirDistance;
float HorizonHazeDistance;

//The wall clock, for the wind bands travelling through the far canopy.
float TropicalTime;

//--- Form constants ------------------------------------------------------------------------------------

//What a shore IS, rather than what this shore is set to — the meadow's rosette rule, so these live here
//and not on the config. The bare band a coast keeps at its waterline, in world units of height above the
//water, and the rise over which the jungle closes above that band.
static const float SHORE_SAND_FRINGE = 1.1;
static const float JUNGLE_RISE = 4.0;

//How far the sand's own ripple darkens its troughs. The cheapest ambient occlusion there is, and the one
//thing that makes a ripple read on ground the sun is not raking — Desert.fx's lesson, which this scene
//was missing entirely (#268): the ripple existed only as a tilt of the normal, and on flat sand under a
//high sun a tilt draws nothing whatever its amplitude. Measured before the fix, the beach's sand had a
//luminance sd of 4.4 against the desert's 6.0 from the same vantage under the same dome — near enough the
//same AMPLITUDE, and the difference was that the desert's is organised and shaded and this was neither.
static const float RIPPLE_SHADE = 0.24;

//THE FOAM LINE (#445). The one thing every reference of a tropical waterline has and this beach had none
//of: a thin white lace where the last of a wave runs out on the wet sand. It is on the LAND and not on the
//water - Sea.fx draws the lagoon and its whitecaps, and a lagoon this calm makes none at its own edge, so
//the surf's residue has to be sand shading. Keyed on height above the water like the wet band it sits in,
//so it follows both coasts' wiggling waterlines exactly and costs no new field to do it.
//
//The band's middle stands a little ABOVE the water, which is where the swash actually dies: a line centred
//on the waterline itself is half under the lagoon and reads as a ring drawn round the island.
static const float FOAM_CENTRE = 0.12;     //world units above the water level
static const float FOAM_HALF = 0.42;       //half-width of the band
static const float FOAM_STRENGTH = 0.55;   //how far the sand goes towards white in the band's middle
static const float FOAM_LACE_SCALE = 0.75; //the lace's frequency, in cycles per world unit
static const float FOAM_DRIFT = 0.10;      //how fast the lace creeps along the shore

//How far the far shore's beach goes to pale dry sand
static const float FAR_BEACH = 0.8;

//How far the air's colour leans from the skyline's to the zenith's
static const float AIR_BLUE = 0.45;

//THE SAND UNDER THE LAGOON (#968). Sea.fx's shallows now let the bed show, and the light that reaches it has crossed
//the water twice: the red goes first, so white sand under a metre of water is the pale turquoise every reference
//(968-zimage, 968-klein) draws, and deeper it is gone into the lagoon's own colour. That tint is a multiplication,
//which a premultiplied blend over the sand cannot do, so it is done here, per channel, over the depth to the water
//level and back (BED_EXTINCTION: per world unit of depth). And the sun through a moving surface draws CAUSTICS on the
//bed: a network of bright lines where two drifting ridged noises meet, strongest a little under the surface, gone
//with depth, faded with the pixel footprint like everything else here. Under the water only, behind a branch on
//the depth, so the dry beach pays nothing.
static const float3 BED_EXTINCTION = float3(0.95, 0.24, 0.20);
//How much brighter the sand under the water is than the wet band in the air over it: the band's darkening (`wet`) is
//the surf's, and a white bed under clear water is the brightest thing in every reference
static const float BED_BRIGHT = 1.35;
static const float BED_BRIGHT_RAMP = 0.4;
static const float CAUSTIC_SCALE = 0.55;     //the network's cells per world unit, about two units across
static const float CAUSTIC_SPEED = 0.16;     //how fast the two layers drift
static const float CAUSTIC_STRENGTH = 0.9;   //against the sun's own light on the sand
static const float CAUSTIC_DEPTH = 0.6;      //how fast they fade with depth, per world unit
static const float CAUSTIC_MAX_DEPTH = 3.0;  //and the depth past which no pixel computes them

//THE JUNGLE ON THE FAR SHORE (#1218), a crown to a cell of a jittered lattice: lit domes with the dark between them, each crown
//its own green. From a play lens the near flank stands 300 units out, where a crown is some thirty pixels across at 1080 rows.
static const float CROWN_CELLS = 0.15;        //crowns a world unit: between six and seven units across
static const float CROWN_HEIGHT = 2.6;        //how high a crown stands over the dark round it, world units (it tilts the normal)
static const float CROWN_DARK = 0.30;         //how much light gets down between two crowns
static const float CROWN_WRAP = 0.30;         //a crown scatters the light it takes, so the sun wraps this far round it
static const float CROWN_RAGGED = 1.5;        //how far a crown's edge wanders, world units: round crowns on a lattice read as cobbles
static const float CROWN_CLUMPS = 0.45;       //the clumps of leaves that edge is made of, cycles a world unit
static const float CROWN_LEAVES = 0.55;       //how far a clump of leaves tilts the crown it is on

//A crown's dome (1 its top, 0 the dark between) and its two rolls; `slope` is its height's, worked out and not read off the screen:
//below High a pixel is a pixel, and the screen's derivatives (PerturbNormalFromHeight) shaded the whole ridge in two-pixel squares.
//Of the four cells nearest, not nine: a crown missed by that stands over half a cell off, where its dome is in the dark anyway
float3 JungleCrown(float2 xz, out float2 slope)
{
    float2 clumps = float2(GradientNoise2(xz * CROWN_CLUMPS), GradientNoise2(xz * CROWN_CLUMPS + 19.7));
    float2 p = (xz + CROWN_RAGGED * 2.0 * clumps) * CROWN_CELLS;
    float2 i = floor(p - 0.5);
    float2 f = p - i;
    float best = 8.0;
    float2 roll = 0.0;
    float2 off = 0.0;

    [unroll]
    for (int y = 0; y <= 1; y++)
    {
        [unroll]
        for (int x = 0; x <= 1; x++)
        {
            float2 cell = float2(x, y);
            float2 dice = NoiseHash22(i + cell);
            float2 toSite = f - (cell + 0.5 + 0.4 * dice);
            float d = dot(toSite, toSite);
            if (d < best)
            {
                best = d;
                roll = dice;
                off = toSite;
            }
        }
    }

    slope = CROWN_HEIGHT * CROWN_CELLS * -4.0 * off + CROWN_LEAVES * clumps;

    return float3(saturate((1.0 - 2.0 * best) * (1.0 + 0.9 * clumps.x)), roll * 0.5 + 0.5);
}

//--- The land ------------------------------------------------------------------------------------------

//CoastRadius, ShoreRingRadius, ChannelMask and TropicalHeight are TropicalTerrain.fxh's (#968), with the land's uniforms.

struct TropicalVertexInput
{
    float4 Position : POSITION0;
};

struct TropicalVertexOutput
{
    float4 Position : SV_POSITION;
    float3 WorldPosition : TEXCOORD0;
};

TropicalVertexOutput TropicalVS(TropicalVertexInput input)
{
    TropicalVertexOutput output;

    //Local grid position + the snapped origin gives the world XZ; the land is sampled there, so it sits
    //still in the world while the grid slides under it
    float2 worldXZ = input.Position.xz + OriginXZ;
    float3 worldPosition = float3(worldXZ.x, TropicalHeight(worldXZ), worldXZ.y);

    output.WorldPosition = worldPosition;
    output.Position = mul(mul(float4(worldPosition, 1.0), View), Projection);

    return output;
}

//--- The air -------------------------------------------------------------------------------------------

//AN EXTINCTION BY DISTANCE and nothing else (#1218, the outback's since #967). What it replaced was two stages: a pale tint by
//the square of the distance, then the dome's HorizonColor by its eighth power, whole at 480 units because the grid ended there.
//The ridge stands at 300 to 420, so it was laid over the jungle by a half and more and the owner saw pale hills with nothing on
//them. Past the grid there is the far ring now, and the last fade to the drawn sky (FarFadeToSky) hides where it ends.
//
//The air's own colour is the sky drawn behind the pixel, leaned to the zenith's: what scatters in over a few kilometres of clear
//sea air is bluer than the skyline, and it is what sets the second range behind the first. The ground and the far shore's trees
//take it here, in one copy.
float3 TropicalAir(float3 color, float3 worldPosition)
{
    float3 toPixel = worldPosition - CameraPosition;
    float dist = length(toPixel);
    bool farSky = FarFade.y > FarFade.x;
    float3 behind = farSky ? FarSkyAt(toPixel.y / max(dist, 1e-3)) : HorizonColor;

    color = lerp(color, lerp(behind, ZenithColor, AIR_BLUE), 1.0 - exp(-dist / AirDistance));

    return FarFadeToSky(color, worldPosition);
}

//--- The surface ---------------------------------------------------------------------------------------

//THE CUTS (#1097): the island's hole and the far ring's inner square. A program that may discard writes its depth after
//it has run, so while it writes depth nothing in its own draw is rejected early. Where the scene supersamples (High and
//Ultra) the depth is laid first by the cuts alone (TropicalDepth, below) and this program then shades the whole ground
//on it, writing none; below that the ground is one pass with this program, as it always was (TerrainGridCache says
//why).
//The cutting entry points and the depth twins call this themselves, before anything else: written that way both
//profiles compile a cutting program to the instructions it had before the cuts had a name
//(docs/rendering/opengl-es.md).
//⚠ Every clip() of this ground belongs in here. One its program makes anywhere else, which the depth twin does
//not, leaves the twin's depth where no colour is written: on High and Ultra a hole, through which whatever was drawn
//before the ground shows (TerrainDepthTwinSourceTests fails on it). Below those tiers nothing would show it.
void TropicalCuts(float2 xz)
{
    //Cut the island's footprint out of the terrain (see IslandHoleRadius). 0 (no island drawn) keeps it all.
    clip(length(xz) - IslandHoleRadius);
    FarRingClip(xz);
}

float4 TropicalSurface(TropicalVertexOutput input)
{
    float3 worldPosition = input.WorldPosition;

    float dist = distance(CameraPosition, worldPosition);
    float footprint = length(fwidth(worldPosition.xz));

    //The base normal, taken PER PIXEL from the height field's own gradient (three taps) rather than
    //interpolated from a per-vertex normal. Interpolating a coarse displaced grid's per-vertex normal
    //is what left a Mach-band grid across the old dunes; evaluated per pixel the shading is smooth
    //whatever the tessellation.
    float e = 1.5;
    float2 summits = 0.0;
    [branch]
    if (length(worldPosition.xz) > RingRadius - RingNoise - e)
        summits = TropicalSummits(worldPosition.xz);
    float here = TropicalHeightUnder(worldPosition.xz, summits);
    float hx = TropicalHeightUnder(worldPosition.xz + float2(e, 0.0), summits);
    float hz = TropicalHeightUnder(worldPosition.xz + float2(0.0, e), summits);

    float2 slope = float2(hx - here, hz - here) / e;
    float3 baseNormal = normalize(float3(-slope.x, 1.0, -slope.y));

    //--- Where the ground is vegetated -----------------------------------------------------------------
    //The far shore ridge is the jungle; the near beach is sand, all the way to its own waterline. Two
    //separate questions, and #268 was them being answered by one term: WHICH landmass this is (a radial
    //gate, so the near beach can never turn green under a dome that wants it to), and HOW VEGETATED it
    //is (its own height above the water — a coast is bare sand at the waterline and jungle above it).
    //
    //It used to be `ring * fringe`, where `ring` is the ridge's own RISE — the same 95-unit ramp
    //(RingWidth) that lifts the ridge in the height field. Greenness therefore grew OUTWARD: zero at
    //the ridge's inner edge and full only most of a hundred units further out, i.e. over the crest and
    //beyond. The near flank is the whole of what the lagoon and the play camera look at, and it was
    //sand by construction — measured across the ridge band at (204, 199, 168), red over green, with no
    //green in it anywhere. The jungle was on the far side.
    float b = atan2(worldPosition.z, worldPosition.x);

    //The gate is now SHORT — a couple of units of feather either side of the far coastline. It only
    //separates the two landmasses; it no longer decides how green anything is. The channel needs no gate of its own: its ground
    //is under the water, and the hills going down to it are as green as the rest (gated, the range's end stood bare, #1218).
    float onRidge = smoothstep(-2.0, 8.0, length(worldPosition.xz) - ShoreRingRadius(b));

    //The bare band every shore keeps at its waterline, and the rise over which the jungle closes above
    //it. Form constants rather than config dials (the meadow's rosette rule): they say what a shore IS,
    //and the hills stand tens of units out of the water, so all but their own beach comes up green.
    float fringe = smoothstep(SHORE_SAND_FRINGE, SHORE_SAND_FRINGE + JUNGLE_RISE, here - WaterLevelY);
    float green = onRidge * fringe;

    //A broad field doing two jobs: the sand's patch tone and the canopy's dry patches. One octave —
    //everything above this scale is carried by the crowns and the grain, and nothing below the
    //pixel frequency at any distance this is drawn from.
    float broad = GradientNoise2(worldPosition.xz * 0.017);

    //The sand's ripple, combed downwind — what the wind lays on a beach. Computed HERE rather than down
    //in the normal block, because it now does two jobs: it tilts the normal (as it always did) and it
    //shades its own troughs (as it never did, which is #268's second finding). Band-limited against the
    //footprint, so both jobs fade together into smooth distant sand rather than into a crawl.
    //The domain scale is the SECOND half of #268's sand finding, and the measurable one. At 0.85 a ripple
    //was about 1.2 world units across — three times finer than the desert's (whose crest lines run about
    //3.9 apart) — so `Fbm2BandLimited`'s own contract band-limited it away at a third of the distance and
    //the beach was smooth everywhere the eye actually looks. Shading the troughs of a field nothing can
    //resolve buys nothing: measured, the shading alone moved the sand's luminance sd 4.42 → 4.70 against
    //the desert's 5.98, and coarsening it is what closes the rest.
    float rippleDomain = 0.28;
    //Four octaves rather than three, since the coarsest is now three times coarser: the family still reaches
    //down to the half-unit detail the near sand had, and the band-limit drops each one as it becomes
    //unresolvable rather than all of them at once.
    //Behind a branch: under the jungle there is no sand to see, and it was four octaves on every pixel of the hills.
    float ripple = 0.0;
    [branch]
    if (green < 1.0)
        ripple = Fbm2Combed(worldPosition.xz * rippleDomain, WindDirection, 2.2, 4, footprint * rippleDomain);

    //--- The sand --------------------------------------------------------------------------------------
    float3 sand = lerp(SandColor, SandColorPale, saturate(0.5 + broad * 1.6));

    //The ripple's own shading. This is the whole of the fix: a normal tilt only draws where the light
    //rakes across it, and a beach is flat ground under a sun that mostly does not — so the troughs are
    //darkened directly. Rides the same band-limited field the tilt does, so it cannot alias.
    sand *= 1.0 - RIPPLE_SHADE * saturate(0.5 - ripple * 1.6);

    //WET SAND just above the waterline — darker and a little heavier the nearer the water reaches,
    //which is how a beach says where its surf dies. Keyed on HEIGHT above the water, not on distance
    //to the coast, so it follows the wiggling waterline of either coast exactly.
    float wet = 1.0 - smoothstep(0.12, 1.05, here - WaterLevelY);
    sand *= lerp(1.0, 0.60, wet * (1.0 - onRidge * FAR_BEACH));

    //The far shore's beach is a thread under the jungle, and the references draw it as the brightest line in the picture
    sand = lerp(sand, SandColorPale * 1.3, onRidge * FAR_BEACH);

    //The foam line, over the wet band and inside it. It is LACE and not a stripe: a swash line is scalloped,
    //and a smooth band at a constant height reads as a contour drawn round the island - which is exactly
    //what the shore ring's own radial construction would give it. The lace is one octave of the same
    //gradient noise creeping slowly along the shore, so the line breathes without any surf being simulated.
    //It rides `wet`, so foam can only appear where the sand is wet, and it fades with the same footprint
    //band-limit everything else on this beach does.
    float toWater = here - WaterLevelY;
    float foamBand = smoothstep(FOAM_HALF, 0.0, abs(toWater - FOAM_CENTRE));
    float lace = 0.45 + 0.55 * saturate(GradientNoise2(worldPosition.xz * FOAM_LACE_SCALE
        + WindDirection * (TropicalTime * FOAM_DRIFT)) * 1.9 + 0.5);
    sand = lerp(sand, SandColorPale * 1.35, saturate(foamBand * lace * wet) * FOAM_STRENGTH);

    //The shell-and-coral grain, one hash per pixel over a fine lattice, gone within a few units — the
    //fade finishes while a cell is still two pixels wide (the desert's grain rule).
    float grainFade = saturate(1.0 - footprint * 90.0);
    sand *= 1.0 + NoiseHash22(floor(worldPosition.xz * 45.0)).x * 0.14 * grainFade;

    //--- The jungle ------------------------------------------------------------------------------------
    //Behind a branch, so the beach never looks a crown up. The crowns fade into their own mean where one is under a few pixels.
    float3 veg = 0.0;
    float2 crownSlope = 0.0;
    [branch]
    if (green > 0.0)
    {
        float3 tree = JungleCrown(worldPosition.xz, crownSlope);
        float seen = saturate(1.6 - footprint * CROWN_CELLS * 3.2);
        float crown = lerp(0.6, tree.x, seen);
        crownSlope *= seen * green * green;

        veg = lerp(VegetationColor, VegetationDry, saturate(0.42 - broad * 1.5 + (tree.y - 0.5) * 0.9 * seen));
        veg *= lerp(CROWN_DARK, 1.15, crown) * (1.0 + (tree.z - 0.5) * 0.5 * seen);

        //The wind in the canopy: brightness riding a plane wave laid along it, the savanna's grass trick at a distance. Mild.
        veg *= 1.0 + CanopyWindStrength * sin(dot(worldPosition.xz, WindDirection) * 0.14 - TropicalTime * 1.2);
    }

    float3 albedo = lerp(sand, veg, green);

    //--- Normal ----------------------------------------------------------------------------------------
    //The crowns' slope on the ground's own, then the sand's ripple, which also shaded it above
    float3 crowned = normalize(float3(-slope.x - crownSlope.x, 1.0, -slope.y - crownSlope.y));
    float3 normal = PerturbNormalFromHeight(crowned, worldPosition, ripple * SandRelief * (1.0 - green));

    //--- Lighting --------------------------------------------------------------------------------------
    float sunlight = CloudSunlight(worldPosition, SunDirection);

    //The sun's cast shadows (#471), into the same sunlight factor the clouds dim, so everything read off it
    //is shadowed at once. What casts here: the palms and the rocks, which is what a beach is: palm shadows on
    //sand.
    [branch]
    if (ShadowStrength > 0.0)
        sunlight *= SunShadow(worldPosition, baseNormal, SunDirection);

    float wrap = CROWN_WRAP * green;
    float ndotl = saturate((dot(normal, SunDirection) + wrap) / (1.0 + wrap));

    //Hemisphere sky light: up-facing ground takes the zenith, faces turned to the skyline take the horizon
    float3 skyAmbient = lerp(HorizonColor, ZenithColor, saturate(normal.y * 0.5 + 0.5));

    float3 color = albedo * (skyAmbient * AmbientStrength + SunColor * ndotl * sunlight);

    //Under the lagoon (#968): see THE SAND UNDER THE LAGOON above
    float underwater = WaterLevelY - here;
    [branch]
    if (underwater > 0.0)
    {
        //The caustics only where the lagoon's shallows show the bed (Sea.fx's ShoreClarity hides 99 % of it by
        //CAUSTIC_MAX_DEPTH): the whole floor under the opaque lagoon is shaded too, since the land is drawn first
        float seenCaustic = saturate(1.0 - footprint * CAUSTIC_SCALE * 4.0);
        [branch]
        if (underwater < CAUSTIC_MAX_DEPTH && seenCaustic > 0.0)
        {
            float2 cp = worldPosition.xz * CAUSTIC_SCALE;
            float drift = TropicalTime * CAUSTIC_SPEED;
            float lines = min(1.0 - abs(GradientNoise2(cp + float2(drift, 0.6 * drift))),
                1.0 - abs(GradientNoise2(cp * 1.37 + float2(5.2, 1.3) - float2(0.4 * drift, drift))));
            float caustic = pow(saturate(lines), 12.0) * seenCaustic * smoothstep(0.0, 0.25, underwater)
                * exp(-underwater * CAUSTIC_DEPTH);
            color += albedo * SunColor * (sunlight * saturate(SunDirection.y) * CAUSTIC_STRENGTH * caustic);
        }

        //Brightened over the first BED_BRIGHT_RAMP of depth, not at the waterline: a step there drew the old hard line again
        color *= lerp(1.0, BED_BRIGHT, smoothstep(0.0, BED_BRIGHT_RAMP, underwater)) * exp(-2.0 * underwater * BED_EXTINCTION);
    }

    return float4(TropicalAir(color, worldPosition), 1.0);
}

float4 TropicalPS(TropicalVertexOutput input) : COLOR
{
    TropicalCuts(input.WorldPosition.xz);
    return TropicalSurface(input);
}

technique Tropical
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL TropicalVS();
        PixelShader = compile PS_SHADERMODEL TropicalPS();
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
float4 TropicalGroundDepthPS(TropicalVertexOutput input) : COLOR
{
    TropicalCuts(input.WorldPosition.xz);
    return 0.0;
}

technique TropicalDepth
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL TropicalVS();
        PixelShader = compile PS_SHADERMODEL TropicalGroundDepthPS();
    }
};
#endif

//--- The jungle on the far shore (#1218) ----------------------------------------------------------------

//High and Ultra's trees on the front range (TropicalFarStand): broadleaves by the thousand and the beach's palms, instanced in
//a far stand's units (StandTree.fxh, the daytime forest's and the aurora's), lit as the painted crowns under them are and in
//their air.
#include "StandTree.fxh"

float3 StandAlbedo;      //this kind's leaves (linear)
float3 StandBark;        //and its trunk and limbs
float StandTipLight;     //how much lighter the young growth on some clumps is

struct StandVertexOutput
{
    float4 Position : SV_POSITION;
    float3 WorldPosition : TEXCOORD0;
    float3 Normal : TEXCOORD1;
    float3 Material : TEXCOORD2;     //bark, leaves or young growth; the light that gets to it; the tint
};

StandVertexOutput StandVS(StandVertexInput input, StandInstanceInput instance)
{
    StandVertexOutput output;

    float3 world = StandTreePosition(input, instance, 1.0);

    output.WorldPosition = world;
    output.Normal = StandTreeNormal(input.Normal, instance);
    output.Material = float3(input.Material.xy, instance.Shape.z);
    output.Position = mul(mul(float4(world, 1.0), View), Projection);

    return output;
}

float4 StandPS(StandVertexOutput input) : COLOR
{
    float3 normal = normalize(input.Normal);
    float3 albedo = StandAlbedo * input.Material.z * (1.0 + StandTipLight * saturate(input.Material.x));
    albedo = lerp(albedo, StandBark, saturate(-input.Material.x));

    float wrap = saturate((dot(normal, SunDirection) + CROWN_WRAP) / (1.0 + CROWN_WRAP));
    float3 sky = lerp(HorizonColor, ZenithColor, saturate(normal.y * 0.5 + 0.5));
    float3 color = albedo * input.Material.y * (sky * AmbientStrength + SunColor * wrap * CloudSunlight(input.WorldPosition, SunDirection));

    return float4(TropicalAir(color, input.WorldPosition), 1.0);
}

technique TropicalStand
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL StandVS();
        PixelShader = compile PS_SHADERMODEL StandPS();
    }
};

//--- The height probe (#590) ----------------------------------------------------------------------------

//TerrainMirror.Tropical's field, for the Testbed's mirrorcheck (see HeightProbe.fxh).
#define HEIGHT_PROBE_MIRRORED(p) TropicalHeight(p)
#include "HeightProbe.fxh"
