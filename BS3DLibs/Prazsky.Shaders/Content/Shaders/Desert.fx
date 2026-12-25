//Draws a Sahara: rolling sand dunes stretching to a hazed horizon, alive with wind. It is a scene variant
//(NumPad2 cycles city -> sea -> savanna -> desert -> mountain -> ...); the round stone island stays as the
//platform standing in the sand, exactly as it floats on the sea and stands in the grass.
//
//Nothing grows in a Sahara, so what moves is the wind and the sand it carries: fine ripples crawl down the
//dunes and a veil of blown dust drifts across them, both scrolling downwind off the wall clock. The dunes
//themselves are REAL geometry - a camera-centred grid (the shared CreateGridMesh, like the sea, savanna,
//mountains and meadow) displaced in the vertex shader and snapped to its own cell on the CPU each frame, so
//the surface never swims as the camera moves - because a dune with no silhouette against the sky is just a
//lit patch of floor. Flat in a clearing the island stands in (world origin), rising into dunes with distance,
//the same clearing-then-terrain shape its sibling scenes use since the arena became the small round island.
//
//The one thing the terrain does deliberately, and the whole reason this scene was reworked before: the base
//NORMAL is taken PER PIXEL from the height field's own gradient (three cheap DesertHeight taps in the pixel
//shader), NOT interpolated from a per-vertex normal. Interpolating a coarse displaced mesh's per-vertex normal
//is exactly what left a faint facet / Mach-band grid across the old dunes; evaluating the gradient per pixel
//makes the shading smooth regardless of tessellation, so the grid is gone (this is what the savanna's rework
//taught, applied here so the Sahara can come back clean).
//
//THE SAND ITSELF is the part that was rebuilt, and the reason is what the flat version looked like: one
//uniform tan, ripples that read as a regular diagonal crosshatch (which is what a sum of plane-wave sines
//always reads as - see Noise.fxh's opening), and dunes whose tops were the rounded crest of a sine. Real
//wind-rippled sand is none of those. It is braided: sets of wavy lines running across the wind, each set
//wandering, one taking over from another in patches. What is drawn here is that structure, described under
//SandLayer - a technique whose lineage is Shane's "Desert Sand" on Shadertoy, rewritten in this project's
//idiom because the original cannot be used as it stands: its hashes are sine-based (which band differently
//across drivers - Noise.fxh exists to end that) and it has no footprint band-limiting at all, relying on a
//distance fade that would flatten near sand along with far.
//
//Shared between the game and the map editor (built for Shader Model 5.0, and for 3.0 on OpenGL ES for Android,
//ShaderTarget.fxh). It borrows the scene toolkit: the sky is the dome's two-color gradient in linear radiance,
//every procedural feature band-limits against the pixel footprint, and the cloud shadow is the one shared
//field in Clouds.fxh, so the sand darkens under the very cloud the sky shows overhead (with no deck pushed, or
//one CloudField.SuppressOn zeroed, CloudSunlight is a flat 1.0 - full sun, no shadow).

#include "ShaderTarget.fxh"

#include "Clouds.fxh"
//The sun's cast shadows (#469, in this scene since #471): SceneRenderer renders the map before the scene
//pass and this reads it. See Shadows.fxh for what casts and what a receiver owes.
#include "Shadows.fxh"

//The shared noise library, for the gradient noise the sand pattern and the sand's colour patches are built
//from. Its hashes are the sine-free ones and its gradient noise fades QUINTICALLY, which matters here more
//than anywhere: this field ends up driving a normal, and the cubic fade's discontinuous second derivative
//shows as faint lattice creases the moment it does.
#include "Noise.fxh"

float4x4 View;
float4x4 Projection;

float3 CameraPosition;

#include "FarField.fxh"

//Towards the sun, and the sun's own radiance (the lit-cloud color the weather uses, tinted by the dome)
float3 SunDirection;
float3 SunColor;

//The current dome's gradient in LINEAR radiance - zenith overhead, horizon at the skyline
float3 ZenithColor;
float3 HorizonColor;

//Where the flat grid is pinned this frame (camera XZ snapped to a cell), and the dune-shape dials: the mean
//sand level in the clearing (the island's foot), peak dune height, and the flat clearing that rises into
//dunes over its transition band - the same shape the savanna/mountains/meadow use around the round island.
float2 OriginXZ;

//Radius of the platform footprint cut out of the terrain around the world origin, so the drain funnel below
//the island reads as a drain into a pit rather than a bowl in flat ground (the flat clearing otherwise slices
//across the funnel just below its rim, hiding its depth and swallowing the balls falling through). The Game
//and the Testbed set this to the island's radius, the map editor while its island is shown (I); 0 cuts nothing.
float IslandHoleRadius;

float DesertLevelY;
float DuneAmplitude;
float ClearingRadius;
float ClearingTransition;

//Wall clock (seconds) and the wind, a unit direction in the XZ plane
float DesertTime;
float2 WindDirection;

//Fine wind ripples: peak height and ripple lines per world unit. They do not move - a ripple is carved into
//the dune, and the dial that used to scroll them went with #276; see the ripple domain in DesertPS.
float RippleAmplitude;
float RippleFrequency;

//Blown dust: how strong the veil is, how fast it drifts, and the distance it starts thickening over
float DustStrength;
float DustSpeed;
float DustStart;

//Sand reflectance (linear): the warm ochre of the troughs and the bleached pale of the crests. Sand is never
//one colour, and one colour is exactly what the flat version looked like.
float3 SandColor;
float3 SandColorPale;

//How much of the sky's hemisphere light reaches the flats
float AmbientStrength;

//Sunlight thrown back off the lit sand onto the faces the sun does not reach. It is what makes a slip face read
//warm brown in every reference rather than the sky's blue: the shadowed side of a dune is lit mostly by the
//dune beside it.
float SandBounce;

//How far the distance haze leans from the dome's horizon colour towards the sand's own hue. The air over an erg
//carries its dust, so the far dunes fade warm, not into whatever the horizon of the dome happens to be (under the
//purple and teal domes the far dunes used to fade cyan).
float HazeWarmth;

//How hard the sun glints off the sand at a grazing angle. Sand is close to matte but not matte: quartz grains
//are little mirrors, and a dune with the sun low behind it carries a sheen along its crest lines.
float SheenStrength;

//World distance over which the dunes melt into the skyline haze
float HorizonHazeDistance;

//The murk and the haze's share, shared with the pyramids' foot (#1111)
#include "DesertAir.fxh"

//--- The dune field -----------------------------------------------------------------------------------

//THE DUNES ARE CUT BY THE WIND (redrawn against references rendered locally for this pass). A real dune is
//not a hump: sand climbs a long gentle WINDWARD slope, breaks over a knife-edge crest and avalanches down a
//short steep SLIP FACE on the lee side, and from any low vantage the whole erg reads by that - a bright face
//and a dark face meeting on a sharp line. The field used to be a symmetric waveshaped sine sum, which drew
//rounded lumps with no lee side at all and, repeated to the horizon, a lumpy wall.
//
//So each dune set is a SAWTOOTH along the wind (DuneProfile): the height climbs over DUNE_WINDWARD of the
//period and falls over the rest, its trough rounded flat. The crests are made sinuous by warping the along-wind
//coordinate with slow noise across the wind, and their height wanders along the crest, so no two dunes are the
//same and the rows never read as ploughing. A second, smaller set crossing at an angle takes over where it stands
//taller.
//
//#688, TWICE. The owner flew the desert chapter's tour low over the erg and found the dunes pointed, and the first
//answer rounded every crest - which his verdict (2026-10-02) turned back: a dune keeps its sharp break, the knife edge
//between the windward slope and the slip face that the references have, and "no going back to little hills". What
//was wrong was only the POINTS: where a major and a minor crest met at about the same height, the two corners and the
//max between them made a little pyramid. So a crest is sharp along its dune and ROUNDED ONLY WHERE THE SETS MEET
//(CREST_ROUND, CrestRoundness): its rounding radius is zero wherever one set stands clear of the other and grows to
//CREST_ROUND as their heights come together, and the sets themselves meet in a smooth maximum (SET_BLEND) - all with
//exact gradients, the radius's own included.
//
//⚠ AND A KNIFE EDGE IS ROUNDED TO WHAT ITS SAMPLER CAN RESOLVE, which is the other half of the points. The grid is
//~2.8 units a cell, and a corner sampled at its vertices is a SAWTOOTH wherever the crest runs across the grid at a
//slant: the original dunes' crests stood against the sky as rows of little spikes, the flyover's "pointed" seen
//closest (photographed, #688). So the field takes the width a crest is drawn over (DuneField's crestWidth): two grid
//cells for the vertices (CREST_GRID_WIDTH), and the pixel's own footprint for the per-pixel normal - which keeps the
//light and shade meeting on a line while the silhouette under it is smooth. The two describe one surface but for the
//few units each side of a crest, by design and by no more than the rounding takes off the top.
static const float DUNE_SPACING = 64.0;       //crest to crest along the wind, world units
static const float DUNE_WINDWARD = 0.75;      //the share of each period the windward slope takes
static const float DUNE_MEAN = 0.337;         //the field's mean, sampled numerically, taken back off - see DuneField (0.30 with every crest sharp and a plain max, before #688; 0.403 and 0.436 while #688 rounded them all)

//The shared gradient noise WITH ITS ANALYTIC GRADIENT: (value, d/dx, d/dy). The same hash and the same quintic fade
//as Noise.fxh's GradientNoise2, so the value is that function's to the bit - it has to be, because the vertex shader
//displaces the grid by this field and the pixel shader lights it by its gradient, and the two must describe one
//surface. Written out rather than differenced for cost, which is measured: the dune field has five noises in it,
//and the pixel normal used to be three finite-difference taps of the whole field - fifteen noises a pixel over a
//frame that is mostly sand, +1.6 ms looking across the dunes. One evaluation with its gradient is five.
float3 GradientNoise2Grad(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    float2 du = 30.0 * f * f * (f * (f - 2.0) + 1.0);

    float2 ga = NoiseHash22(i);
    float2 gb = NoiseHash22(i + float2(1.0, 0.0));
    float2 gc = NoiseHash22(i + float2(0.0, 1.0));
    float2 gd = NoiseHash22(i + float2(1.0, 1.0));

    float va = dot(ga, f);
    float vb = dot(gb, f - float2(1.0, 0.0));
    float vc = dot(gc, f - float2(0.0, 1.0));
    float vd = dot(gd, f - float2(1.0, 1.0));

    float k = va - vb - vc + vd;
    float value = va + u.x * (vb - va) + u.y * (vc - va) + u.x * u.y * k;
    float2 gradient = ga + u.x * (gb - ga) + u.y * (gc - ga) + u.x * u.y * (ga - gb - gc + gd)
        + du * (u.yx * k + float2(vb, vc) - va);

    return float3(value, gradient);
}

//How round a crest is WHERE THE TWO SETS MEET (#688), in the units of the profile's two slopes before they meet: there
//the windward rise and the slip face's fall are joined by a smooth minimum over the stretch where they are within this
//of each other - three eighths of a period at DUNE_WINDWARD 0.75, some 24 units of DUNE_SPACING. Everywhere else the
//radius is zero and the crest is the corner the references have. Not normalised back to a peak of one (as the first cut
//of #688 was, through a CREST_PEAK): a crest rounded where the sets cross stands a little lower there - which is the
//saddle a crossing should be - and the profile away from the meetings is the sharp one exactly, flanks included.
static const float CREST_ROUND = 1.0;

//How close in height the two sets have to come, in the field's units, before their crests start to round: the radius
//goes as (1 - (gap / CREST_REACH)^2)^2, flat where the sets are equal and where it lets go. ⚠ A smooth function of
//its inputs is not enough: the heights it is fed have to be smooth too (see DuneField), or the radius changes slope on
//the crest line itself and the surface inherits the crease.
static const float CREST_REACH = 0.3;

//And both sets have to BE there: two sets equally near zero - an interdune flat, or a lone low dune with no other set
//under it - are not a meeting, and without this the radius was non-zero over two thirds of the field (sampled) and
//rounded every low dune's crest. Gated on the product of the two heights, which is smooth where a minimum would crease
//the radius along the line the sets are equal on: a smoothstep from nothing to full at both this high.
static const float CREST_GATE = 0.2;

//How softly the two dune sets hand over, in the field's units (#688): a smooth maximum instead of a max, whose corner
//was the POINT where a major and a minor crest crossed - a little pyramid at every crossing, the "pointed" part.
static const float SET_BLEND = 0.35;

//The narrowest a crest is GEOMETRY, in world units: two cells of the desert's vertex grid (DesertBackdrop's
//TerrainPass's extent / (gridN - 1), 1000 / 359 = 2.79). A constant rather than the GridCell uniform because the C#
//mirror (TerrainMirror) has to displace by the same field and knows no grid; change the grid and change this.
static const float CREST_GRID_WIDTH = 5.6;

//The radius in a set's slope units that rounds its crest over `width` world units: the corner's stretch |d| < r is
//2 r W (1 - W) of a period, W = DUNE_WINDWARD (the warp stretches it a little either way).
float CrestRadiusFor(float width, float spacing)
{
    return width / (2.0 * DUNE_WINDWARD * (1.0 - DUNE_WINDWARD) * spacing);
}

//One dune set's profile along its own cycle coordinate at a crest radius (zero is the sharp break), the profile's
//derivative with respect to that coordinate, and with respect to the radius.
float DuneProfile(float cycles, float radius, out float slope, out float radiusSlope)
{
    float t = frac(cycles);
    float rise = t / DUNE_WINDWARD;
    float fall = (1.0 - t) / (1.0 - DUNE_WINDWARD);
    float riseSlope = 1.0 / DUNE_WINDWARD;
    float fallSlope = -1.0 / (1.0 - DUNE_WINDWARD);

    //The crest: min(rise, fall) less (r - |d|)^2 / 4r within r of the corner - the quadratic smooth minimum, continuous
    //in value and slope. Its slope is the lower line's pulled half way to the other's by w = (r - |d|) / r, and its
    //derivative in r is -(1 - (d / r)^2) / 4 = -w (2 - w) / 4. A radius of zero is held off zero by a hair the mirror
    //holds off it too, so the sharp profile is the same arithmetic and not a branch.
    float r = max(radius, 1e-4);
    float d = rise - fall;
    float side = d >= 0.0 ? 1.0 : -1.0;
    float w = max(r - abs(d), 0.0) / r;
    float m = min(rise, fall) - 0.25 * r * w * w;
    float mSlope = (d >= 0.0 ? fallSlope : riseSlope) + 0.5 * w * side * (riseSlope - fallSlope);
    float mRadius = -0.25 * w * (2.0 - w);

    float h = saturate(m);
    float inside = (m > 0.0 && m < 1.0) ? 1.0 : 0.0;

    //h^1.5: flat in the interdune trough
    float root = sqrt(h);
    slope = 1.5 * root * mSlope * inside;
    radiusSlope = 1.5 * root * mRadius * inside;

    return h * root;
}

//The crest radius where the two sets stand `gap` apart in height and their heights multiply to `both`, and its
//derivatives with respect to each (#688)
float CrestRoundness(float gap, float both, out float gapSlope, out float bothSlope)
{
    float x = gap / CREST_REACH;
    float q = max(1.0 - x * x, 0.0);
    float near = q * q;
    float nearSlope = 2.0 * q * (-2.0 * x / CREST_REACH);

    float gate = CREST_GATE * CREST_GATE;
    float y = saturate(both / gate);
    float present = y * y * (3.0 - 2.0 * y);
    float presentSlope = 6.0 * y * (1.0 - y) / gate;

    gapSlope = CREST_ROUND * nearSlope * present;
    bothSlope = CREST_ROUND * near * presentSlope;

    return CREST_ROUND * near * present;
}

//smoothstep(0.2, 0.75, x) with its derivative
float DuneStrength(float x, out float slope)
{
    float t = saturate((x - 0.2) / 0.55);
    slope = 6.0 * t * (1.0 - t) / 0.55;

    return t * t * (3.0 - 2.0 * t);
}

//The dune field in units of DuneAmplitude, and its exact gradient. The mean goes back off because the whole field is
//multiplied by the clearing ramp: a field with a mean would rise with the ramp and the desert would read as a shallow
//bowl with the island at the bottom of it.
float DuneField(float2 p, float crestWidth, out float2 gradient)
{
    float2 wind = normalize(WindDirection + float2(1e-4, 0.0));
    float2 across = float2(-wind.y, wind.x);

    float along = dot(p, wind);
    float side = dot(p, across);

    //Sinuous crests: the along-wind coordinate bends slowly across the wind, and a little faster everywhere
    float3 n1 = GradientNoise2Grad(float2(side * 0.012, along * 0.004) + 3.7);
    float3 n2 = GradientNoise2Grad(p * 0.021 + 11.0);
    float warped = along + n1.x * 70.0 + n2.x * 12.0;
    float2 warpedGradient = wind + 70.0 * (n1.y * 0.012 * across + n1.z * 0.004 * wind) + 12.0 * 0.021 * n2.yz;

    //The crest's height wanders along it, so the dunes are not one extruded profile - and where it runs low the
    //dune is let go altogether rather than kept small. A dune a fraction of a unit high still has the full slip
    //face of its period, and turned away from a low sun that face is a line of shade a few pixels wide: the first
    //build drew them all over the interdune flats as thin dark cracks.
    float3 n3 = GradientNoise2Grad(float2(side * 0.009, along * 0.006) + 5.3);
    float strengthSlope;
    float strength = DuneStrength(0.6 + 1.2 * n3.x, strengthSlope);
    float2 strengthGradient = strengthSlope * 1.2 * (n3.y * 0.009 * across + n3.z * 0.006 * wind);

    float majorCycles = warped / DUNE_SPACING;
    float2 majorCyclesGradient = warpedGradient / DUNE_SPACING;

    //The secondary set, 35 degrees off the wind and a little under half the spacing, let go the same way and more often
    float2 wind2 = float2(wind.x * 0.819 - wind.y * 0.574, wind.x * 0.574 + wind.y * 0.819);
    float3 n4 = GradientNoise2Grad(p * 0.017 + 29.0);
    float3 n5 = GradientNoise2Grad(p * 0.008 + 41.0);
    float minorStrengthSlope;
    float minorStrength = DuneStrength(0.45 + 1.2 * n5.x, minorStrengthSlope);
    float2 minorStrengthGradient = minorStrengthSlope * 1.2 * 0.008 * n5.yz;
    float minorSpacing = DUNE_SPACING * 0.46;
    float minorCycles = (dot(p, wind2) + n4.x * 20.0) / minorSpacing;
    float2 minorCyclesGradient = (wind2 + 20.0 * 0.017 * n4.yz) / minorSpacing;

    //Where do the sets meet (#688)? The gap between their heights decides how round the crests are made, zero wherever
    //one set stands clear of the other. ⚠ Measured on the heights at the GRID'S FLOOR radius, not the sharp ones: a sharp
    //height has a corner on its own crest, so a radius driven by it changed slope exactly on the line it was meant to
    //round, and the fold came back - by review, 6 % of the meetings still turned the normal over 15 degrees across the
    //crest's centre. At a fixed radius the heights' slopes are continuous, and so is the radius's.
    float gridRadiusA = CrestRadiusFor(CREST_GRID_WIDTH, DUNE_SPACING);
    float gridRadiusB = CrestRadiusFor(CREST_GRID_WIDTH, minorSpacing);
    float gridSlopeA, gridSlopeB, unusedA, unusedB;
    float majorAtGrid = DuneProfile(majorCycles, gridRadiusA, gridSlopeA, unusedA);
    float minorAtGrid = DuneProfile(minorCycles, gridRadiusB, gridSlopeB, unusedB);
    float majorHeight = majorAtGrid * strength;
    float minorHeight = minorAtGrid * 0.5 * minorStrength;
    float2 majorHeightGradient = gridSlopeA * majorCyclesGradient * strength + majorAtGrid * strengthGradient;
    float2 minorHeightGradient = 0.5 * (gridSlopeB * minorCyclesGradient * minorStrength + minorAtGrid * minorStrengthGradient);
    float gapSlope, bothSlope;
    float meeting = CrestRoundness(majorHeight - minorHeight, majorHeight * minorHeight, gapSlope, bothSlope);
    float2 meetingGradient = gapSlope * (majorHeightGradient - minorHeightGradient)
        + bothSlope * (minorHeight * majorHeightGradient + majorHeight * minorHeightGradient);

    //Each set's radius: the meeting's, and never under what rounds its crest over crestWidth - joined as a root of
    //squares, which is smooth where a max would crease the radius where the two cross
    float majorFloor = CrestRadiusFor(crestWidth, DUNE_SPACING);
    float majorRadius = sqrt(meeting * meeting + majorFloor * majorFloor);
    float2 majorRadiusGradient = meeting / max(majorRadius, 1e-4) * meetingGradient;
    float minorFloor = CrestRadiusFor(crestWidth, minorSpacing);
    float minorRadius = sqrt(meeting * meeting + minorFloor * minorFloor);
    float2 minorRadiusGradient = meeting / max(minorRadius, 1e-4) * meetingGradient;

    float majorSlope, majorRadiusSlope;
    float majorProfile = DuneProfile(majorCycles, majorRadius, majorSlope, majorRadiusSlope);
    float major = majorProfile * strength;
    float2 majorGradient = (majorSlope * majorCyclesGradient + majorRadiusSlope * majorRadiusGradient) * strength
        + majorProfile * strengthGradient;

    float minorSlope, minorRadiusSlope;
    float minorProfile = DuneProfile(minorCycles, minorRadius, minorSlope, minorRadiusSlope);
    float minor = minorProfile * 0.5 * minorStrength;
    float2 minorGradient = 0.5 * ((minorSlope * minorCyclesGradient + minorRadiusSlope * minorRadiusGradient) * minorStrength
        + minorProfile * minorStrengthGradient);

    //A long low swell under the whole erg, so the dune rows ride over rises rather than lying on a table
    float2 k1 = float2(0.017, 0.011);
    float2 k2 = float2(-0.009, 0.021);
    float swell = 0.22 * sin(dot(p, k1)) + 0.12 * sin(dot(p, k2) + 1.7);
    float2 swellGradient = 0.22 * cos(dot(p, k1)) * k1 + 0.12 * cos(dot(p, k2) + 1.7) * k2;

    //A smooth maximum, not a sum (see above) and since #688 not a plain max either: max + k/4 w^2, w the share of
    //SET_BLEND the two sets are apart by, so a crossing is a saddle rather than a point. The gradient is the taller
    //set's, pulled half way to the other's by w - the two agree where the sets are equal.
    float apart = major - minor;
    float majorSide = apart >= 0.0 ? 1.0 : -1.0;
    float w = max(SET_BLEND - abs(apart), 0.0) / SET_BLEND;
    float dunes = max(major, minor) + 0.25 * SET_BLEND * w * w;
    gradient = (apart >= 0.0 ? majorGradient : minorGradient) - 0.5 * w * majorSide * (majorGradient - minorGradient)
        + swellGradient;

    return dunes + swell - DUNE_MEAN;
}

//The full displaced sand height at a world point, and its gradient: flat at DesertLevelY inside the clearing around
//the island, rising into dunes with distance. The vertex shader displaces by the height and the pixel shader lights
//by the gradient - the one field, its crests drawn over crestWidth world units (#688: the grid's two cells for the
//vertices, the pixel's footprint for the normal - see the dune field's opening).
float DesertHeight(float2 p, float crestWidth, out float2 gradient)
{
    float dist = max(length(p), 1e-3);
    float t = saturate((dist - ClearingRadius) / ClearingTransition);
    float ramp = t * t * (3.0 - 2.0 * t);
    float2 rampGradient = (6.0 * t * (1.0 - t) / ClearingTransition) * (p / dist);

    float2 fieldGradient;
    float field = DuneField(p, crestWidth, fieldGradient);

    gradient = DuneAmplitude * (rampGradient * field + ramp * fieldGradient);

    return DesertLevelY + DuneAmplitude * ramp * field;
}

struct DesertVertexInput
{
    float4 Position : POSITION0;
};

struct DesertVertexOutput
{
    float4 Position : SV_POSITION;
    float3 WorldPosition : TEXCOORD0;
};

DesertVertexOutput DesertVS(DesertVertexInput input)
{
    DesertVertexOutput output;

    //Local grid position + the snapped origin gives the world XZ; the dunes are sampled there, so they sit
    //still in the world while the grid slides under them
    float2 worldXZ = input.Position.xz + OriginXZ;
    float2 unusedGradient;
    float3 worldPosition = float3(worldXZ.x, DesertHeight(worldXZ, CREST_GRID_WIDTH, unusedGradient), worldXZ.y);

    output.WorldPosition = worldPosition;
    output.Position = mul(mul(float4(worldPosition, 1.0), View), Projection);

    return output;
}

//--- The sand's surface -------------------------------------------------------------------------------

//A 2D rotation. Each set of ripple lines is laid at its own small angle, and it is the SMALL difference
//between the angles that makes the pattern read as sand rather than as corduroy.
float2 Rot2(float2 p, float angle)
{
    float s = sin(angle);
    float c = cos(angle);

    return float2(p.x * c - p.y * s, p.x * s + p.y * c);
}

//One set of repeat ripple lines, from a phase in cycles. A triangle wave, rounded, with a little of a PEAKY
//variant mixed in so the crests keep an edge instead of reading as a corrugation of pure sines.
//
//`sharpen` fades that peaky part out as the pixels stop resolving it, and it is a separate control from the
//amplitude for a reason worth keeping: the shaping is a NONLINEARITY, so it generates harmonics well above
//the fundamental. Fading the fundamental's amplitude alone would leave those harmonics at full strength to
//alias into a shimmer - the crests would be the last thing to fade and the first thing to crawl.
float RippleLine(float cycles, float sharpen)
{
    //Repeat triangle wave, 0 at the trough and 1 at the crest.
    float t = abs(frac(cycles) - 0.5) * 2.0;

    float rounded = t * t * (3.0 - 2.0 * t);

    //Zero over the whole lower half and rising steeply after it: a crest with a flank rather than a hump.
    float peaky = saturate(t * t * (2.0 * t - 1.0));

    return lerp(rounded, peaky, 0.35 * sharpen);
}

//One layer of the sand pattern, and the whole trick is here.
//
//Two sets of lines are laid at slightly different angles (+10 and -9 degrees - enough that they cross
//visibly, little enough that they still read as one family of ripples running across the wind), each made
//WAVY by perturbing its across-line phase with gradient noise, and then SCREEN-BLENDED with a weight that
//wanders over the ground.
//
//Every one of those three parts is load-bearing. One set alone is corduroy. A straight average of two sets is
//a lattice - the same failure as multiplying sines instead of summing them, which the ball relief records. It
//is blending them with a field that wanders that makes each set own the ground in patches and hand over to
//the other, which is what the braided look of wind-rippled sand actually is. And the SCREEN blend rather than
//a mix, because where the two sets cross their crests should stay bright: averaging darkens exactly the
//intersections the eye reads the weave from.
//
//The perturbing noise runs at roughly the line frequency itself - deliberately fast. A slow perturbation
//bends the whole set like a bent comb; one at the line spacing makes each line wander independently of its
//neighbours, which is what stops the set reading as a printed pattern.
float SandLayer(float2 p, float frequency, float resolvable, float sharpen)
{
    //A third of a period of wander, faded with the resolvable factor along with everything else: at the
    //distance the lines themselves are gone, a wobble on them is pure noise in the normal.
    float wander = 0.32 * resolvable;

    //The wandering field, taken FIRST because it does two jobs: it is the blend weight below, and it also
    //bends the whole family so the ripples are not one straight march everywhere (see SandPattern on why that
    //job is done here rather than by a second layer). Gradient noise where the original used a transcendental
    //pair - one evaluation instead of four, no preferred direction, and the library's quintic fade leaves no
    //lattice crease in a field that is about to drive a normal.
    float w = saturate(GradientNoise2(Rot2(p, 0.785) * frequency * 0.55) * 1.4 + 0.5);

    //A SLOW BEND of the whole family, added to the position and not multiplied into the frequency. That
    //distinction is the trap this cost a rebuild to learn, and it is worth stating plainly: scaling the
    //frequency by a field means the phase carries `coordinate * field`, and the coordinate here is a WORLD
    //position running to +-500. The phase gradient then goes as the coordinate times the field's gradient -
    //hundreds of cycles per unit - while `resolvable` above is still computed from the nominal frequency and
    //has no idea. The near sand came out as a violent rainbow moire across the entire frame. Adding to the
    //position instead is bounded by construction: it shifts the lines where they are without ever changing
    //how fast they repeat, so the band-limit stays true.
    float2 bend = p + w * 0.6;

    float2 a = Rot2(bend, 0.175);
    float line1 = RippleLine(a.y * frequency + GradientNoise2(a * frequency * 1.40) * wander, sharpen);

    float2 b = Rot2(bend, -0.157);
    float line2 = RippleLine(b.y * frequency + GradientNoise2(b * frequency * 0.95) * wander + 0.5, sharpen);

    return 1.0 - (1.0 - line1 * (1.0 - w)) * (1.0 - line2 * w);
}

//The sand pattern. Returns 0..1 and it is a HEIGHT in spirit - the normal comes off it through
//PerturbNormalFromHeight, and the colour darkens in its troughs, which is what makes the ripples read even on
//the faces the sun is not raking.
//
//`footprint` is the screen pixel's size in world units, the same yardstick every other procedural feature in
//this project band-limits against. The resolvable factor reaches zero exactly at Nyquist for the line
//spacing (a period of 1/frequency needs a footprint under 1/(2*frequency)), so the ripples fade into smooth
//sand as the pixels lose them rather than aliasing into a crawl. The sharpening fades QUADRATICALLY faster,
//for the reason RippleLine gives.
//
//ONE layer, and that is a measured decision rather than a simplification. The original stacks a second layer
//turned 15 degrees and a quarter finer, mixed into the first by a further noise field - four more gradient
//noise evaluations per pixel, on a shader that already covers the whole frame. Measured on this scene at
//ssaa 2: the two-layer version cost 47.6 -> 30.5 FPS against the flat sand it replaced, i.e. +56 % frame
//time, which is not a backdrop's share of the frame. What the second layer bought was large-scale VARIETY in
//the ripple field, and most of that can be had for nothing instead: SandLayer already computes a wandering
//field for its blend, so the same field is fed back as a slow BEND of the line family's position. The ripples
//then wander across the dunes in broad sweeps rather than marching straight, and it costs one multiply and
//one add. (It must be a bend of the position and not of the frequency - see SandLayer for what that mistake
//looked like on screen.)
float SandPattern(float2 p, float footprint)
{
    float f = RippleFrequency;

    float resolvable = saturate(1.0 - 2.0 * f * footprint);
    float sharpen = resolvable * resolvable;

    //No early exit once the pattern is unresolvable, tempting as it is. This value feeds ddx/ddy through
    //PerturbNormalFromHeight, and `resolvable` varies per pixel - so a branch on it would diverge inside a
    //quad exactly along the line where the ripples fade out, and the derivatives of a quad whose lanes took
    //different paths are undefined. The lerp below does the same job for a handful of ALU.
    float pattern = SandLayer(p, f, resolvable, sharpen);

    //Towards flat sand (0.5) rather than towards zero, so fading the pattern out does not also darken the
    //distance through the trough shading below.
    return lerp(0.5, pattern, resolvable);
}

//THE CUTS (#1097): the island's hole and the far ring's inner square. A program that may discard writes its depth after
//it has run, so while it writes depth nothing in its own draw is rejected early. Where the scene supersamples (High and
//Ultra) the depth is laid first by the cuts alone (DesertDepth, below) and this program then shades the whole ground on
//it, writing none; below that the ground is one pass with this program, as it always was (TerrainGridCache says why).
//The cutting entry points and the depth twins call this themselves, before anything else: written that way both
//profiles compile a cutting program to the instructions it had before the cuts had a name
//(docs/rendering/opengl-es.md).
//⚠ Every clip() of this ground belongs in here. One its program makes anywhere else, which the depth twin does
//not, leaves the twin's depth where no colour is written: on High and Ultra a hole, through which whatever was drawn
//before the ground shows (TerrainDepthTwinSourceTests fails on it). Below those tiers nothing would show it.
void DesertCuts(float2 xz)
{
    //Cut the island's footprint out of the terrain (see IslandHoleRadius). 0 (no island drawn) keeps it all.
    clip(length(xz) - IslandHoleRadius);
    FarRingClip(xz);
}

float4 DesertSurface(DesertVertexOutput input)
{
    float3 worldPosition = input.WorldPosition;

    float dist = distance(CameraPosition, worldPosition);
    float footprint = length(fwidth(worldPosition.xz));

    //The base dune normal, taken PER PIXEL from the height field's gradient rather than interpolated from a
    //per-vertex normal - this is what removes the coarse mesh's facet/grid pattern. The gradient is ANALYTIC since
    //the dune pass (see GradientNoise2Grad): it was three finite-difference taps of the field, which the dunes'
    //noise made fifteen noises a pixel. Exact, it also draws the crest as the corner it is rather than smearing it
    //over the taps' 1.5 units.
    //Its crests drawn over two pixels rather than the grid's two cells (#688): sharp where the eye can see a line. And
    //never wider than the vertices' own: in the far erg a pixel's footprint passes two cells (~300 units out from a
    //camera 15 up at 3840x1600, by review's estimate), and the normal would shade a crest rounder than it is drawn
    float2 duneSlope;
    DesertHeight(worldPosition.xz, min(2.0 * footprint, CREST_GRID_WIDTH), duneSlope);
    float3 duneNormal = normalize(float3(-duneSlope.x, 1.0, -duneSlope.y));

    //The ripple field's domain: WARPED BY THE DUNE'S OWN SLOPE so the lines bend as they run over a crest and
    //pool in the hollows. That warp is the difference between ripples that belong to the dune and ripples
    //that are wallpaper laid over it, and it is free here - the slope is the same one the normal above was
    //built from.
    //
    //⚠ AND IT IS STATIC (#276). This used to add `WindDirection * DesertTime * RippleSpeed` at 1.4 world
    //units a second, and that is the fault the owner reported as the sand "just looking wrong": a sand
    //ripple is a ridge CARVED INTO the dune, and scrolling the field slides every ridge across the surface
    //it is cut into - the exact wallpaper the paragraph above sets out to avoid, added two lines under it.
    //Measured on two frames 0.6 s apart, the whole sand surface had changed in essentially every pixel.
    //Nor is it a matter of a slower speed: real ripples migrate centimetres in an hour, so at any speed the
    //eye can see, the motion is wrong. What moves in a desert is the AIR - the dust veil further down, which
    //has its own DustSpeed and keeps it. `RippleSpeed` is gone rather than zeroed, here and in
    //DesertSceneConfig: a dial whose only correct value is zero is a trap for whoever finds it next.
    float2 ripplePos = worldPosition.xz + duneSlope * 1.6;

    float pattern = SandPattern(ripplePos, footprint);

    //Fine wind ripples tilt the dune normal; they carry the whole sense of a surface crawling in the wind
    float3 normal = PerturbNormalFromHeight(duneNormal, worldPosition, pattern * RippleAmplitude);

    //--- The sand's colour ---------------------------------------------------------------------------
    //Sand is not one colour, and one colour is what this read as before: a flat tan the eye takes for a lit
    //floor. A broad field mixes the bleached pale of the crests against the warm ochre of the troughs, and
    //the same field - offset, so the two do not move together - varies the brightness of whatever that gave.
    //Patches with no tone read as stains and tone with no patches reads as vignetting; it takes both.
    //
    //ONE evaluation for both, and one octave rather than an fBm. Three of them measured as a real share of
    //this shader's cost for a difference nobody can point at: the field is only ever asked for a broad
    //mottle, and the ripples and the grain already carry every frequency above it. It is far below the pixel
    //frequency at any distance the sand is drawn from, so it needs no band-limiting either.
    float broad = GradientNoise2(worldPosition.xz * 0.055);

    float3 sand = lerp(SandColor, SandColorPale, saturate(broad * 1.6 + 0.5));

    sand *= lerp(0.80, 1.20, saturate(broad * -2.1 + 0.5));

    //Shading in the ripple troughs, independent of the sun. It is the cheapest kind of ambient occlusion and
    //it is what makes the ripples read on the faces the sun is NOT raking - with the normal tilt alone, a
    //dune's shadowed flank goes back to being a flat patch of colour.
    sand *= 0.58 + 0.52 * pattern;

    //And the grains themselves, close up: one hash per pixel over a fine world lattice, gone within a few
    //units. Sand at arm's length is not smooth, and this is the only cue at that distance that says so.
    //
    //A hard-edged per-cell value is its own aliasing source, so the fade has to be finished BEFORE the cells
    //reach pixel size, not at it: the lattice is 60 cells per unit and this reaches zero at a footprint of
    //1/120, i.e. while a cell is still two pixels across. Faded at the cell size instead, the grain would
    //spend its last few metres as a crawling speckle.
    float grainFade = saturate(1.0 - footprint * 120.0);
    sand *= 1.0 + NoiseHash22(floor(worldPosition.xz * 60.0)).x * 0.16 * grainFade;

    //--- Lighting ------------------------------------------------------------------------------------
    //Sand is a near-matte diffuse surface: the sun rakes the dunes (lit windward faces, shadowed lee ones)
    //and the sky fills the rest. The cloud shadow dims the sun exactly as it does for the whole scene.
    float sunlight = CloudSunlight(worldPosition, SunDirection);

    //The sun's cast shadows (#471), into the same sunlight factor the clouds dim, so everything read off it
    //is shadowed at once. What casts here: the island and the gun on the sand. The dune normal rather than
    //the rippled one, so the ripples do not put the sand in and out of its own bias.
    [branch]
    if (ShadowStrength > 0.0)
        sunlight *= SunShadow(worldPosition, duneNormal, SunDirection);

    float ndotl = saturate(dot(normal, SunDirection));

    //Hemisphere sky light: up-facing sand takes the zenith, slopes towards the skyline take the horizon
    float3 skyAmbient = lerp(HorizonColor, ZenithColor, saturate(normal.y * 0.5 + 0.5));

    //The bounce off the lit sand (see SandBounce): strongest on faces turned away from the sun, and it goes where
    //the sun goes, since it is the sun's light at second hand
    float3 bounce = SunColor * saturate(SunDirection.y + 0.2) * SandColorPale * SandBounce * (1.0 - ndotl * sunlight);

    float3 color = sand * (skyAmbient * AmbientStrength + SunColor * ndotl * sunlight + bounce);

    //The sheen. Quartz grains are little mirrors, so sand is not quite matte: with the sun low, its crest
    //lines catch a glint. A wide Blinn lobe rather than a tight one - the reflection is off a million grains
    //facing every way, so it is a broad sheen and not a highlight - and gated on ndotl, or the lee faces
    //would glint in light that never reaches them.
    float3 towardsEye = normalize(CameraPosition - worldPosition);
    float3 halfway = normalize(SunDirection + towardsEye);
    float sheen = pow(saturate(dot(normal, halfway)), 12.0);

    color += SunColor * sheen * SheenStrength * ndotl * sunlight;

    //Blown dust: a veil of sand-colored haze drifting downwind, thickening with distance so the far dunes
    //dissolve into a windblown murk. Its noise comes from the shared cloud field's generator (included
    //above), scrolled along the wind.
    float2 dustP = (worldPosition.xz + WindDirection * DesertTime * DustSpeed) * 0.03;
    float dust = saturate(CloudNoise(dustP) * 0.5 + 0.5);
    dust *= DustStrength * saturate(dist / DustStart);
    //The warm murk the far erg fades into (DesertAir.fxh). The dust veil takes it too - it used to add the
    //horizon colour itself, which is where the cyan came from under the cool domes.
    float3 murk = DesertMurk();

    float3 dustColor = lerp(SandColor * skyAmbient * 2.0, murk, 0.5);
    color = lerp(color, dustColor, saturate(dust));

    //Horizon haze, into the warm murk. It used to go straight to HorizonColor on the argument that matching it hides
    //the finite grid's edge against the dome, and that argument did not hold: under dome 13 the uniform is teal
    //while the dome draws its horizon lilac-grey, in the Game and the Testbed alike, so the far dunes stood against
    //the sky as a teal band that matched nothing. What stands there now is the erg's own dust-hazed skyline, which
    //is what the edge of a desert looks like. The pyramids' foot takes the same air (Pyramid.fx), so where the
    //stone meets the sand the two are hazed alike.
    color = lerp(color, murk, DesertHaze(dist));

    return float4(FarFadeToSky(color, worldPosition), 1.0);
}

float4 DesertPS(DesertVertexOutput input) : COLOR
{
    DesertCuts(input.WorldPosition.xz);
    return DesertSurface(input);
}

technique Desert
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL DesertVS();
        PixelShader = compile PS_SHADERMODEL DesertPS();
    }
};

//THE FAR RING'S PROGRAM (#1424), found by its name (FarField.FarRingTechnique): the air and nothing else. The ring draws
//only past the camera grid's square, over 480 units from the lens, and from HorizonHazeDistance (420) out DesertHaze is 1:
//whatever DesertSurface makes of the sand there, its last lerp takes none of it. So this is that program's own picture
//without working it out, on every tier, at about a tenth of the ring's cost at Low (docs/scenes/desert.md, "The far
//dunes"). ⚠ It holds only while the haze is complete short of the ring's inner edge (DesertFarRingTests). It has no depth
//twin: a hidden pixel shaded with this costs no more than one thrown away.
float4 DesertReducedPS(DesertVertexOutput input) : COLOR
{
    DesertCuts(input.WorldPosition.xz);
    return float4(FarFadeToSky(DesertMurk(), input.WorldPosition), 1.0);
}

technique DesertReduced
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL DesertVS();
        PixelShader = compile PS_SHADERMODEL DesertReducedPS();
    }
};

//THE DEPTH ALONE (#1097): the technique the camera grid draws with, again with nothing but its cuts in the
//pixel program (<technique>Depth). Where the scene supersamples, the grid's depth is laid with it first and the ground is
//then shaded on it without writing depth: a pixel a nearer rise hides is thrown away before its program runs, whichever
//way the lens looks, and a discard costs nothing in a program that writes no depth (TerrainGridCache.DrawSeenBlocks).
//The vertex program is the technique's own, or the two depths would not be the same bits. DirectX only:
//OpenGL ES does not promise one depth from two programs, and there every draw is the one pass it was.
#if !OPENGL
float4 DesertGroundDepthPS(DesertVertexOutput input) : COLOR
{
    DesertCuts(input.WorldPosition.xz);
    return 0.0;
}

technique DesertDepth
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL DesertVS();
        PixelShader = compile PS_SHADERMODEL DesertGroundDepthPS();
    }
};
#endif

//--- The height probe (#590) ----------------------------------------------------------------------------

//TerrainMirror.Desert's field, for the Testbed's mirrorcheck (see HeightProbe.fxh). DesertHeight hands its
//gradient back through an out parameter, which a macro cannot take, hence the wrapper.
float DesertProbeHeight(float2 p)
{
    float2 unusedGradient;
    return DesertHeight(p, CREST_GRID_WIDTH, unusedGradient);
}

#define HEIGHT_PROBE_MIRRORED(p) DesertProbeHeight(p)
#include "HeightProbe.fxh"
