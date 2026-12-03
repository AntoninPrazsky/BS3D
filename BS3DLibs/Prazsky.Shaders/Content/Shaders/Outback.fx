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

//--- The land ------------------------------------------------------------------------------------------

//How far past its base line a formation's talus reaches, as a multiple of its own radius. It is also the figure a
//FOOTPRINT is made of (see FootprintRadius): a formation's margin inside its lattice cell is its full reach, so nothing
//it draws crosses into a cell that is not read, and the polar mesh that draws it covers that reach and no more. Every
//kind is cut INTO this and none stands out of it.
#define TALUS_REACH 1.3

//--- The kinds (#1227) ---------------------------------------------------------------------------------
//The owner: "each one should be different, they should not repeat". The scene had a loaf and a cluster, and a loaf
//differed from the next only in its size, so a skyline was one ribbed muffin eight times. A formation is one of six
//kinds now, each with a fall, a foot and a colour of its own, and its figures are rolled widely inside its kind
//(FormOf; the references are 1227-zimage, 1227-klein and 1227-flux3).
#define KIND_LOAF 0.0        //Uluru: a long block, its crown sloping to one end, its gullies deep on one side and gone on the other
#define KIND_CLUSTER 1.0     //Kata Tjuta: three to five tall domes with gorges between them
#define KIND_MESA 2.0        //Mount Conner: a flat cap with a cliff round it, standing on a long skirt of scree
#define KIND_BUTTE 3.0       //a painted hill of beds: ledges of hard rock over slopes of soft, cream and red
#define KIND_WHALEBACK 4.0   //a low long bare back, steep at one end
#define KIND_PILLAR 5.0      //Chambers Pillar: one column on a cone of its own rubble

//WHICH KIND STANDS WHERE IS LAID OUT, NOT ROLLED. A roll puts two of a kind side by side as often as not, and two alike
//side by side is the whole complaint. The eight slots below are a colouring of the lattice: no cell has the kind of any
//of the eight round it, and a loaf or a cluster is two cells from its next, each of the other kinds 2.8. A third of the
//cells are empty and every formation wanders in its own, so the pattern is not seen. ⚠ Whole numbers over powers of two
//are exact in a float, which is what lets TerrainMirror lay them out alike.
#define KIND_SHIFT float2(1.0, 2.0)

float KindAt(float2 cellId)
{
    float2 cell = cellId + KIND_SHIFT;
    float odd = frac(cell.x * 0.5) * 2.0;
    float slot = frac((cell.x + cell.y) * 0.25) * 4.0;

    float even = slot < 0.5 ? KIND_LOAF : slot < 1.5 ? KIND_MESA : slot < 2.5 ? KIND_LOAF : KIND_WHALEBACK;
    float other = slot < 0.5 ? KIND_BUTTE : slot < 1.5 ? KIND_CLUSTER : slot < 2.5 ? KIND_PILLAR : KIND_CLUSTER;

    return odd < 0.5 ? even : other;
}

//The longest a formation may be, radius times elongation, in cells: its reach is 1.3 times this
#define ROCK_LONGEST 0.30

//The tallest a formation of any kind but a cluster stands, in RockHeight
#define ROCK_TALLEST 1.15

//How many of the boulders are a heap of several, the rest one rock
#define HEAP_CHANCE 0.55

//A cluster's dome: how far its own talus reaches in its radii, and the talus' share of the cluster's height
#define DOME_SKIRT 0.08
#define DOME_REACH 1.25
#define MAX_DOMES 5

//The golden angle (2.39996 rad) a cluster's domes are turned round its centre by, as a rotation
#define GOLDEN_COS -0.7373688
#define GOLDEN_SIN 0.6754903

//How a bed of a butte climbs: over the first LEDGE_RUN of its width it is soft rock's slope and gains LEDGE_LOW of its
//height, and the rest is the hard ledge's little cliff
#define LEDGE_RUN 0.76
#define LEDGE_LOW 0.34

//How many lobes a formation's broad outline has, as a radius in the noise's domain
#define OUTLINE_LOBES 0.95

//Where the rock's own last fade into the sky begins and ends, from the lens (see the end of ShadeOutback)
#define ROCK_FADE_START 1000.0
#define ROCK_FADE_END 1450.0

//How many streak features run round a formation's unit circle, as a radius in the noise's domain.
#define STREAK_RING 32.0

static const float PI = 3.14159265;

//The outcrops' lattice is turned against the monoliths', so the two grids share no lines.
static const float2 OUTCROP_FRAME = float2(0.8253, 0.5647);

//The profile of a BORNHARDT: a loaf, walls standing near vertical to a rounded crown. The CROWN is a superellipse,
//sqrt(1 - t^p): p = 2 is a round dome, higher p a flatter top breaking more abruptly into the wall. The WALL
//multiplies it down to nothing over the last `wall` of the radius, so the foot meets the plain rather than
//standing on it on a knife edge. The pow is kept off an exact zero, which some compilers turn into a NaN.
float Bornhardt(float t, float squareness, float wall)
{
    float clamped = saturate(t);

    return sqrt(saturate(1.0 - pow(max(clamped, 1e-4), squareness))) * smoothstep(1.0, 1.0 - wall, clamped);
}

#include "Rocks.fxh"

//One lattice cell's formation: whether it has one, where and how it lies, and what it is
struct RockRoll
{
    bool Stands;         //false: an empty cell, or the clearing has it
    float2 Cell;
    float2 Centre;       //in the cell's own 0..1 frame
    float CellSize;
    float Seed;
    float Kind;
    float Radius;        //in cells
    float Elongation;
    float2 Axis;         //the formation's long axis
    float2 RollA;
    float2 RollB;
    float2 RollE;
    float2 RollF;
};

//The rolls of one cell. Independent hashes rather than one reused - a size correlated with a bearing is a texture
//nobody would name but the eye would still catch. The MARGIN keeps the formation inside its own cell by its full reach
//(radius x apron x elongation), which is what lets only the pixel's own cell be read.
//`monolith` is the big lattice, whose formations have kinds; a boulder is a heap or a single rock by its own roll.
RockRoll RollRock(float2 p, float cellSize, float seed, float chance, bool monolith)
{
    RockRoll roll;
    float2 cellId = floor(p / cellSize);
    roll.Cell = cellId;
    roll.CellSize = cellSize;
    roll.Seed = seed;
    roll.RollA = NoiseHash22(cellId + seed) * 0.5 + 0.5;
    float2 rollB = NoiseHash22(cellId + seed + 23.7) * 0.5 + 0.5;
    float2 rollC = NoiseHash22(cellId + seed + 57.1) * 0.5 + 0.5;
    float2 rollD = NoiseHash22(cellId + seed + 91.3) * 0.5 + 0.5;

    roll.RollB = rollB;
    roll.Axis = RollDirection(rollD);

    if (monolith)
    {
        //A whaleback is long and narrow, a pillar's hill small and round, the rest between
        roll.Kind = KindAt(cellId);
        float2 radii = roll.Kind == KIND_WHALEBACK ? float2(0.085, 0.115) : roll.Kind == KIND_PILLAR ? float2(0.085, 0.120)
            : roll.Kind == KIND_LOAF ? float2(0.090, 0.165) : float2(0.115, 0.165);
        float2 lengths = roll.Kind == KIND_WHALEBACK ? float2(2.2, 3.1) : roll.Kind == KIND_PILLAR ? float2(1.0, 1.3)
            : roll.Kind == KIND_LOAF ? float2(1.0, 2.2) : float2(1.0, 1.7);
        roll.Radius = lerp(radii.x, radii.y, rollB.x);
        roll.Elongation = min(lerp(lengths.x, lengths.y, rollD.y), ROCK_LONGEST / roll.Radius);
    }
    else
    {
        roll.Kind = roll.RollA.y < HEAP_CHANCE ? KIND_CLUSTER : KIND_LOAF;
        roll.Radius = lerp(0.045, 0.085, rollB.x);
        roll.Elongation = lerp(1.0, 1.35, rollD.y);
    }

    //The clamp only stops a jitter box going NEGATIVE if the ranges are ever widened (ROCK_LONGEST gives 0.39)
    float margin = min(roll.Radius * TALUS_REACH * roll.Elongation, 0.45);
    roll.Centre = margin + rollC * (1.0 - 2.0 * margin);

    //THE CLEARING IS DECIDED PER FORMATION, by how near its edge comes: a formation is whole or not there at all
    float2 centreWorld = (cellId + roll.Centre) * cellSize;
    float2 towards = RotateInto(centreWorld, roll.Axis);
    float reach = roll.Radius * TALUS_REACH * cellSize * length(float2(towards.x * roll.Elongation, towards.y)) / max(length(centreWorld), 1.0);
    roll.Stands = roll.RollA.x <= chance && length(centreWorld) - reach > ClearingRadius;

    roll.RollE = NoiseHash22(cellId + seed + 131.9) * 0.5 + 0.5;
    roll.RollF = NoiseHash22(cellId + seed + 173.3) * 0.5 + 0.5;

    return roll;
}

//The two lattices (TerrainMirror carries the same figures). The boulders' is read in its own turned frame.
RockRoll RollMonolith(float2 p)
{
    return RollRock(p, RockSpacing, 13.7, RockChance, true);
}

RockRoll RollOutcrop(float2 p)
{
    return RollRock(p, OutcropSpacing, 71.3, OutcropChance, false);
}

//Where a point lies in a formation's own frame: turned to its bearing, stretched along it, in its radii
float2 InFormation(RockRoll roll, float2 p)
{
    float2 local = RotateInto(p / roll.CellSize - roll.Cell - roll.Centre, roll.Axis);
    local.x /= roll.Elongation;

    return local / roll.Radius;
}

//A formation's footprint is an ellipse along its own axis: TALUS_REACH times its radius across, that times its
//elongation along. OutbackRockDiscs lays each polar mesh over this ellipse, a hair larger - one formula, read in both
//places through TerrainMirror.
bool InsideFootprint(RockRoll roll, float2 p)
{
    float2 local = InFormation(roll, p);

    return roll.Stands && dot(local, local) < TALUS_REACH * TALUS_REACH;
}

//Whether world point p lies inside a monolith's footprint: what a boulder's mesh stops on (OutbackRockCuts)
bool InsideMonolith(float2 p)
{
    return InsideFootprint(RollMonolith(p), p);
}

//What a formation is built of, rolled inside its kind
struct RockForm
{
    float Height;       //of its crown, in RockHeight or OutcropHeight
    float CliffFoot;    //where the cliff stands, in radii: 1 for what has no skirt
    float2 Wall;        //how much of the cliff's radius it falls over, at the steep end and at the other
    float Squareness;   //the crown's: 2 is a round dome, 7 a table
    float Skirt;        //how much of the height is the skirt of scree under the cliff
    float Outline;      //how deeply the broad field bites into the outline
    float Cuts;         //how many gullies, as a radius in the noise's domain
    float CutDepth;     //how deeply they cut into the radius
    float CutSharp;     //how narrow they are
    float Lean;         //how much lower the crown is at its far end
    float Beds;         //how many beds it climbs in, 0 for what has no ledges
    float3 Shoulder;    //a second, lower body beside the first: how high against it, how wide, how far off, 0 for none
    float2 LeanTo;      //the bearing of its far end
};

RockForm FormOf(RockRoll roll, bool monolith)
{
    RockForm form;

    //More dice out of the ones there are, by arithmetic rather than by a hash of their own: a hash takes the fraction of
    //a product near 20 000, where one rounding of the compiler's folded constants would break TerrainMirror's copy
    float4 dice = frac(float4(roll.RollE.y * 5.31 + roll.RollF.x * 3.17, roll.RollF.y * 6.11 + roll.RollB.x * 3.37,
        roll.RollE.x * 5.83 + roll.RollA.y * 2.71, roll.RollB.y * 4.79 + roll.RollF.x * 2.33));

    form.LeanTo = RollDirection(roll.RollE);

    //A LOAF, the figures the others are said against
    form.Height = lerp(0.50, 1.0, roll.RollB.y);
    form.CliffFoot = 1.0;
    form.Wall = float2(lerp(0.10, 0.20, dice.x), lerp(0.20, 0.50, dice.y));
    form.Squareness = lerp(2.0, 3.4, roll.RollA.y);
    form.Skirt = 0.05;
    form.Outline = 0.30 * dice.y;
    form.Cuts = RibCount * lerp(0.45, 1.5, roll.RollF.x);
    form.CutDepth = RibDepth * lerp(2.2, 0.6, roll.RollF.x) * lerp(0.4, 1.1, roll.RollF.y);    //few and deep, or many and shallow
    form.CutSharp = lerp(1.8, 4.5, dice.x);
    form.Lean = 0.75 * dice.z;
    form.Beds = 0.0;
    form.Shoulder = float3(lerp(0.45, 0.95, roll.RollE.x), lerp(0.34, 0.60, roll.RollE.y), 0.5);

    if (!monolith)
    {
        //A boulder: rounded, no gullies (at 25 across and 5 tall they drew a starfish), lopsided
        form.Height = lerp(0.45, 1.0, roll.RollB.y);
        form.Wall = float2(0.25, 0.60);
        form.Outline = 0.45 * dice.y;
        form.CutDepth = 0.0;
    }
    else if (roll.Kind == KIND_MESA)
    {
        form.Height = lerp(0.50, 0.85, roll.RollB.y);
        form.CliffFoot = lerp(0.58, 0.82, roll.RollF.x);
        form.Wall = float2(0.07, 0.11);
        form.Squareness = 7.0;
        form.Skirt = lerp(0.32, 0.52, roll.RollF.y);
        form.Outline = lerp(0.18, 0.45, dice.y);
        form.Cuts = RibCount * lerp(0.9, 1.6, dice.x);
        form.CutDepth = 0.12;
        form.CutSharp = 4.0;
        form.Lean = 0.22 * dice.z;
        form.Shoulder = 0.0;
    }
    else if (roll.Kind == KIND_BUTTE)
    {
        form.Height = lerp(0.70, 1.10, roll.RollB.y);
        form.CliffFoot = lerp(0.10, 0.34, roll.RollF.x);
        form.Outline = lerp(0.10, 0.35, dice.y);
        form.Cuts = RibCount * lerp(0.9, 1.8, dice.x);
        form.CutDepth = lerp(0.16, 0.42, roll.RollF.y);
        form.CutSharp = 1.5;
        form.Lean = 0.0;
        form.Beds = 3.0 + floor(dice.z * 2.999);
    }
    else if (roll.Kind == KIND_WHALEBACK)
    {
        form.Height = lerp(0.24, 0.42, roll.RollB.y);
        form.Wall = float2(0.10, 0.70);
        form.Squareness = 2.0;
        form.Skirt = 0.04;
        form.Outline = 0.15 * dice.y;
        form.Cuts = RibCount * 0.5;
        form.CutDepth = 0.05;
        form.Lean = lerp(0.15, 0.55, dice.z);
    }
    else if (roll.Kind == KIND_PILLAR)
    {
        form.Height = lerp(0.75, 1.15, roll.RollB.y);
        form.CliffFoot = lerp(0.26, 0.38, roll.RollF.x);
        form.Wall = float2(0.10, 0.34);
        form.Squareness = 9.0;
        form.Skirt = lerp(0.28, 0.46, roll.RollF.y);
        form.Outline = lerp(0.30, 0.60, dice.y);
        form.Cuts = RibCount * 0.8;
        form.CutDepth = 0.34;
        form.CutSharp = 2.0;
        form.Lean = lerp(0.20, 0.50, dice.z);
        form.Shoulder = float3(lerp(0.35, 0.75, dice.y), lerp(0.50, 0.85, roll.RollE.y), 1.0);
    }

    return form;
}

//What one lattice raises at a point, and what the rock there is dressed by
struct RockPoint
{
    float Rise;        //world units over the plain
    float Shape;       //0..1, the coverage rock is blended in by
    float Rib;         //high in a gully, low on a buttress
    float Body;        //0 at the cliff's foot, 1 on the crown; 0 on a skirt of scree
};

//One lattice's formation at p. A point outside its reach costs its frame and nothing else.
RockPoint RockAt(RockRoll roll, float2 p, float height, bool monolith)
{
    RockPoint here;
    here.Rise = 0.0;
    here.Shape = 0.0;
    here.Rib = 0.0;
    here.Body = 0.0;

    float2 local = InFormation(roll, p);
    float d = length(local);
    float2 noiseAt = roll.Cell * 13.1 + roll.Seed;

    [branch]
    if (roll.Stands && d < TALUS_REACH)
    {
        float2 radial = local * rsqrt(max(dot(local, local), 1e-6));

        [branch]
        if (roll.Kind == KIND_CLUSTER)
        {
            //A CLUSTER. The domes are placed round the centre by the golden angle from a rolled start, the first nearest the
            //middle and the tallest; each is a Bornhardt, from a beehive to a round tower by its own roll. Their union is a max, so where two meet
            //their walls cross part way up and the cleft between them is a V of their own walls, and a small one stands far
            //enough out to leave a gorge. They carry no gullies: a dome's flank is smooth in every reference.
            float count = 3.0 + floor(roll.RollF.y * 2.999);
            float best = 0.0;
            float nearest = 1e4;
            float bestBody = 0.0;

            //The golden angle turns the first dome's direction round for the next one, as a rotation by literals (no sin or
            //cos approximation on either side)
            float2 direction = RollDirection(roll.RollE);

            [unroll]
            for (int i = 0; i < MAX_DOMES; i++)
            {
                float2 dh = frac(roll.RollE * (3.17 + 2.31 * i) + roll.RollF.yx * (1.93 + 0.77 * i) + float2(0.43, 0.71) * i);
                float domeRadius = i == 0 ? lerp(0.42, 0.58, dh.y) : lerp(0.24, 0.50, dh.y);
                float spread = i == 0 ? 0.12 * dh.x : lerp(0.44, 1.26 - DOME_REACH * domeRadius, dh.x);

                float2 offset = local - direction * spread;
                float away = length(offset) / domeRadius;
                float present = i < count ? 1.0 : 0.0;
                float taper = frac(dh.x * 3.7 + dh.y * 2.3);
                float tall = (i == 0 ? 1.0 : lerp(0.30, 0.90, frac(dh.x * 5.3 + dh.y * 1.9))) * present;
                float profile = Bornhardt(away, lerp(1.5, 2.8, taper), lerp(0.85, 0.28, taper));
                float h = profile * tall;

                if (h > best)
                {
                    best = h;
                    bestBody = profile;
                }

                nearest = min(nearest, lerp(1e4, away, present));
                direction = float2(direction.x * GOLDEN_COS - direction.y * GOLDEN_SIN, direction.x * GOLDEN_SIN + direction.y * GOLDEN_COS);
            }

            float apron = smoothstep(DOME_REACH, 1.0, nearest);
            here.Body = bestBody;
            here.Rib = -0.3;
            here.Shape = saturate(bestBody + apron * 0.45);
            here.Rise = (best * (1.0 - DOME_SKIRT) + apron * DOME_SKIRT) * lerp(0.62, 1.0, roll.RollB.y) * (monolith ? ClusterHeight : 1.0);
        }
        else
        {
            RockForm form = FormOf(roll, monolith);

            //THE BROAD FIELD and THE GULLIES are sampled on the UNIT CIRCLE of the formation's own frame, so the noise domain
            //is a closed curve with no seam and no pole (the reason this is a direction and not an atan2 bearing). The broad
            //one bites into the outline, so no foot is an ellipse, and says which side the gullies are deep on.
            float broad = GradientNoise2(radial * OUTLINE_LOBES + noiseAt.yx + 4.7);
            float n = GradientNoise2(radial * form.Cuts + noiseAt);

            //A gully is where the field crosses zero: 1 - |n| has a cusp there, squared it rounds off onto the buttress face,
            //so each buttress is a rounded column and each gully a sharp dark V. They cut the RADIUS, so they reach the
            //silhouette and notch the crown's edge, and they fade out towards the crest, where the ribs converge.
            float gully = 1.0 - saturate(abs(n) * form.CutSharp);
            gully *= gully;
            float uneven = saturate(0.5 + broad * 1.9);
            float cut = gully * form.CutDepth * uneven;
            float edge = d * (1.0 + form.Outline * saturate(0.5 - broad * 1.6));
            float toEnd = 0.5 + 0.5 * dot(radial, form.LeanTo);

            here.Rib = gully * 2.0 * uneven - 1.0;

            [branch]
            if (form.Beds > 0.5)
            {
                //A BUTTE: a cone with a little flat top, climbing in beds. Its gullies are a badland's: widest at the foot
                float climb = saturate((TALUS_REACH - edge * (1.0 + gully * form.CutDepth * (0.5 + 0.5 * uneven))) / (TALUS_REACH - form.CliffFoot));
                float bed = climb * form.Beds;
                float within = frac(bed);
                float part = within < LEDGE_RUN ? within * (LEDGE_LOW / LEDGE_RUN) : LEDGE_LOW + (within - LEDGE_RUN) * ((1.0 - LEDGE_LOW) / (1.0 - LEDGE_RUN));

                here.Body = climb;
                here.Shape = saturate(climb * 6.0);
                here.Rise = (bed - within + part) / form.Beds * form.Height;
            }
            else
            {
                float toCliff = edge / form.CliffFoot;
                float body = Bornhardt(toCliff * (1.0 + cut * smoothstep(0.20, 0.62, toCliff)), form.Squareness,
                    lerp(form.Wall.x, form.Wall.y, toEnd));

                //THE SHOULDER, because a bornhardt comes in them (even Uluru is two humps with a saddle) and a pillar with none is
                //a bollard. Its wall is widened by its own scale so it falls over the same world width the main wall does.
                if (form.Shoulder.x > 0.0)
                {
                    float lobe = Bornhardt(length(local - form.LeanTo * (form.CliffFoot * form.Shoulder.z)) / (form.CliffFoot * form.Shoulder.y),
                        form.Squareness, min(form.Wall.x / form.Shoulder.y, 0.9));
                    body = max(body, lobe * form.Shoulder.x);
                }

                float crown = body * (1.0 - form.Lean * saturate(0.5 + 0.5 * dot(local, form.LeanTo) / form.CliffFoot));

                //THE SKIRT: scree, steepest under the cliff and running out at the foot, the gullies carried down it as rills
                float run = saturate((TALUS_REACH - edge * (1.0 + 0.8 * cut * smoothstep(form.CliffFoot, 1.0, edge))) / (TALUS_REACH - form.CliffFoot));
                float skirt = run * (0.45 + 0.55 * run);

                here.Body = body;
                here.Shape = saturate(body + skirt * (form.CliffFoot > 0.99 ? 0.45 : 4.0));
                here.Rise = (crown * (1.0 - form.Skirt) + skirt * form.Skirt) * form.Height;
            }
        }

        here.Rise *= height;
    }

    return here;
}

//The land at a world point: its height, and what the rock there is dressed by.
struct OutbackLand
{
    //World Y of the ground
    float Height;

    //What stands there: the monolith's point, or the boulder's where there is no monolith
    RockPoint Rock;
};

//The plain's own swell: two octaves of gradient noise, genuinely two and not a sine pair. Not gated by the
//clearing, so its mean is honest (no bowl round the island).
float PlainHeight(float2 p)
{
    float swell = GradientNoise2(p * 0.0062) * 0.70 + GradientNoise2(p * 0.0185 + 5.1) * 0.30;

    return OutbackLevelY + PlainRelief * swell;
}

//The whole land at p: the plain, the monoliths and the boulders, by the formations of the cells p lies in.
//TerrainMirror.Outback is this, term for term.
OutbackLand OutbackHeight(float2 p)
{
    RockRoll monolith = RollMonolith(p);
    RockRoll boulder = RollOutcrop(RotateInto(p, OUTCROP_FRAME));
    RockPoint rock = RockAt(monolith, p, RockHeight, true);
    RockPoint outcrop = RockAt(boulder, RotateInto(p, OUTCROP_FRAME), OutcropHeight, false);

    OutbackLand land;

    //A boulder that stands on a monolith's foot is whole at its reach and gone at its wall: one added to the top of it stood
    //up there as a spike, the wall's mesh being far too coarse for it
    float2 off = InFormation(monolith, p);
    if (monolith.Stands) outcrop.Rise *= smoothstep(1.0, TALUS_REACH, length(off));

    land.Height = PlainHeight(p) + rock.Rise + outcrop.Rise;

    //A monolith's BODY always wins: a boulder on a monolith's lower wall would otherwise fan its streaks across it
    if (rock.Shape >= outcrop.Shape || rock.Body > 0.0) land.Rock = rock;
    else land.Rock = outcrop;
    land.Rock.Shape = saturate(rock.Shape + outcrop.Shape);

    return land;
}

//--- The formations' shape, baked (#1227) ---------------------------------------------------------------
//THE PIXEL NEVER EVALUATES THE LAND. A pixel of rock took three taps of the whole height field for its normal and dressed
//itself by what the last of them knew, and with six kinds of formation that was some three thousand instructions: the
//formations cost 4.7 ms of a 10.5 ms frame. None of it ever changes, so it is laid down once instead (technique
//OutbackShapeBake, OutbackRockDiscs.BakeShapes): a tile of an atlas for every footprint, over the very disc its mesh is, which
//holds
//  rg  the land's slope in world XZ (the whole land's: the plain's swell and a boulder on a monolith's foot included)
//  b   the gullies, RockPoint.Rib
//  a   how much of it is rock, 0..1 (the mask rock is blended in by), and over 1 how far up the body it is, RockPoint.Body:
//      the body starts only where the mask is whole, so one channel carries both
//A pixel reads it once. The tile is far finer than the slope's own span, so nothing is lost by it.
texture RockShapes;
sampler RockShapesSampler = sampler_state
{
    Texture = <RockShapes>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = NONE;
    AddressU = Clamp;
    AddressV = Clamp;
};

//One texel of the atlas: a tile's disc stops this far inside the tile, so no pixel filters in its neighbour
float RockShapesTexel;

//How far either side of a texel the land is read for its slope (OutbackBackdrop.SHAPE_SPAN)
#define SHAPE_SPAN 0.6

//What a pixel of a formation is dressed by: its point of the bake, and what its formation is (the same over all of it)
struct RockLook
{
    float2 Slope;
    float Mask;
    float Rib;
    float Body;
    float2 Disc;        //where on its disc, 1 at the footprint's edge: outside a cluster, the bearing on its circuit
    float Kind;
    float Tint;         //its own colour, from the liver red to the pale orange
    float Phase;        //where its beds begin
    float Beds;         //how many beds a butte climbs in
    float Cell;         //a number of its own, for what is rolled along its beds and round its walls
};

//--- The surface ---------------------------------------------------------------------------------------
//The rock's own face (see ShadeOutback): its grain along the beds and across them, a unit of noise domain per world unit
#define FACE_ALONG 0.24
#define FACE_ACROSS 0.46

//Layers of rock a world unit
#define LAYERS 0.55

//How far a layer stands out or back, against the rock's own grain
#define LAYER_STANDS 0.30

//Blocks of scree a world unit
#define SCREE_SCALE 0.80

//A bed's colour, rolled by its place in the pile: deep red, orange or cream
float3 BedColor(float bed, RockLook here, float pale)
{
    float2 roll = NoiseHash22(float2(bed, here.Cell) + 3.3) * 0.5 + 0.5;
    float3 color = lerp(RockColorDeep * 1.5, RockColorBright * 1.15, roll.y);

    return roll.x > pale ? lerp(color, BedColorPale, 0.75) : color;
}

struct OutbackVertexOutput
{
    float4 Position : SV_POSITION;
    float3 WorldPosition : TEXCOORD0;
};

//How the land at a pixel is lit and hazed. `rocky` is false for the plain's meshes, which never hold rock, and the
//compiler drops every rock term from their program; `here` is a formation's point, read off the bake. `onBank` is the bank against the island's drum (#983), whose
//surface is its mesh's (`meshNormal`): the plain's ground worn on it, blended to the plain's normal at its edge.
float3 ShadeOutback(float3 worldPosition, bool rocky, RockLook here, float3 meshNormal, bool onBank)
{
    float dist = distance(CameraPosition, worldPosition);
    float footprint = length(fwidth(worldPosition.xz));

    //The base normal, from the height field's own gradient and not interpolated from a per-vertex one: smooth whatever the
    //tessellation, and the gullies' and buttresses' shading reaches the pixel even where the mesh is coarser than they are.
    //A formation's is baked; the plain's is three taps of its swell.
    float e = 1.5;
    float2 slope = here.Slope;
    float level = 0.0;

    if (!rocky)
    {
        level = PlainHeight(worldPosition.xz);
        slope = float2(PlainHeight(worldPosition.xz + float2(e, 0.0)) - level, PlainHeight(worldPosition.xz + float2(0.0, e)) - level) / e;
    }

    float3 baseNormal = normalize(float3(-slope.x, 1.0, -slope.y));

    //On the bank: the plain's normal where it lies thin, the bank's where it is deep (the Moon's drift, #983)
    if (onBank)
        baseNormal = normalize(lerp(baseNormal, meshNormal, saturate((worldPosition.y - level) * 1.6)));

    float rockMask = rocky ? here.Mask : 0.0;

    //The pixel's size measured off the VIEW RAY rather than off the surface: fwidth of the world position steps
    //once per facet on a wall, and a band limit keyed to it draws the facets.
    float3 towardsEye = normalize(CameraPosition - worldPosition);
    float rayFootprint = dist * length(fwidth(towardsEye));

    //A broad field, one evaluation doing three jobs: the rock's shade-to-sun colour, the ground's sand-to-dust
    //colour, and where the spinifex grows thick.
    float broad = GradientNoise2(worldPosition.xz * 0.021);

    //--- The rock ------------------------------------------------------------------------------------
    float3 rock = 0.0;
    float rockSurface = 0.0;
    float varnish = 0.0;
    float cave = 0.0;
    float talus = 0.0;
    float scree = 0.0;
    float rib = here.Rib;

    if (rocky)
    {
        //How steep it is here: the crown is bald rock, the walls are streaked
        float steep = saturate(1.0 - baseNormal.y * baseNormal.y);
        float wallGate = smoothstep(0.45, 0.85, steep);
        talus = saturate(1.0 - here.Body * 12.0) * (1.0 - wallGate);
        float banded = abs(here.Kind - KIND_BUTTE) < 0.5 ? 1.0 : 0.0;
        float bed = here.Body * here.Beds;

        //WHERE ON THE CIRCUIT: water runs straight down a wall, so a streak must hold still as a point moves down it, and what
        //does not change down a wall is the bearing the formation lies on, or on a cluster the way its dome's wall faces
        float2 facingAway = abs(here.Kind - KIND_CLUSTER) < 0.5 ? -slope : here.Disc;
        float2 bearing = facingAway * rsqrt(max(dot(facingAway, facingAway), 1e-6)) * STREAK_RING + here.Cell * 17.3;

        //THE ROCK'S OWN FACE IS BEDDED: noise in three dimensions squeezed across the beds, so every face is rough and one
        //grain runs through it, over the crown and round the corner alike (a field of XZ with the height folded in smeared
        //down a wall like a brush). A loaf's beds stand nearly on end, as Uluru's do, everything else's lie almost flat.
        //Read where the MESH is: on a cliff a triangle spans several units of the field's height, and read by the field's the
        //grain came out in chevrons, one a facet.
        float3 bedding = here.Kind < 0.5 ? float3(0.887, 0.342, 0.310) : float3(0.070, 0.992, 0.105);
        float3 at = worldPosition;
        float3 q = at * FACE_ALONG + bedding * (dot(at, bedding) * (FACE_ACROSS - FACE_ALONG));
        float3 octaves = saturate(1.0 - 2.0 * rayFootprint * FACE_ACROSS * float3(1.0, 2.13, 4.54));
        rockSurface = 0.44 * octaves.x * GradientNoise3(q) + 0.30 * octaves.y * GradientNoise3(q * 2.13 + 7.1);

        //NEAR: the finest grain, and THE FISSURES, standing lines a slow field crosses zero along
        float fissure = 0.0;
        [branch]
        if (octaves.z > 0.0)
        {
            rockSurface += 0.22 * octaves.z * GradientNoise3(q * 4.54 + 3.7);

            float wide = 0.003 + 0.012 * saturate(0.5 + rockSurface * 2.0);
            fissure = (1.0 - smoothstep(0.0, wide + rayFootprint * 0.11, abs(GradientNoise3(at * float3(0.11, 0.007, 0.11) + rockSurface * 0.045))))
                * lerp(0.3, 1.0, wallGate) * saturate(0.4 + broad * 3.0) * octaves.z * (1.0 - banded);
        }

        //THE LAYERS the rock was laid down in: each stands out or back of its neighbours by a little of its own, with a crisp
        //edge, so a face has ledges and shadow lines in it (every reference) and not a cloud's soft patches
        float layers = dot(at, bedding) * LAYERS + rockSurface * 1.5;
        float layer = floor(layers);
        float layerEdge = saturate(0.16 + rayFootprint * LAYERS * 1.5);
        float layerSeen = saturate(1.0 - rayFootprint * LAYERS * 1.6);
        float stands = lerp(NoiseHash22(float2(layer, here.Cell + 5.1)).x, NoiseHash22(float2(layer + 1.0, here.Cell + 5.1)).x,
            smoothstep(1.0 - layerEdge, 1.0, frac(layers))) * layerSeen * (1.0 - talus);

        //DESERT VARNISH: a threshold of 3D noise on (bearing, height), the gullies lowering the threshold so the
        //streaks crowd where water gathers, band-limited to the field's own average coverage.
        const float streakDown = 0.045;
        const float streakWidth = 1.4;
        float streak = 0.0;

        [branch]
        if (wallGate * rockMask > 0.0)
        {
            float streakField = GradientNoise3(float3(bearing + rockSurface * 0.9, worldPosition.y * streakDown)) + rockSurface * 0.25;
            float streakFootprint = rayFootprint / streakWidth;
            float streakThreshold = 0.12 - rib * 0.30 + broad * 0.45;
            float streakEdge = streakFootprint * 0.35 + 0.03;

            streak = lerp(1.0 - smoothstep(-0.4, 0.4, streakThreshold),
                smoothstep(streakThreshold - streakEdge, streakThreshold + streakEdge, streakField),
                saturate(1.0 - 1.5 * streakFootprint));
        }

        //Only down a wall, and not in its lowest reach, where the rock flakes and hollows. A butte's little ledges have none
        varnish = streak * wallGate * smoothstep(0.12, 0.45, here.Body) * VarnishStrength * (1.0 - banded);

        //THE TONE MUST NOT SATURATE: the weights land inside 0..1 for all but the extremes. The gullies are the
        //deeper red.
        float tone = saturate(0.5 + broad * 0.35 - rib * 0.20 + rockSurface * 1.1 + stands * 0.16);

        rock = lerp(RockColorDeep, RockColorBright, tone);

        //FLAKING: pale patches where the oxidised skin has come away, on the walls, mostly low, never under a streak
        //Its edge is a step in the rock, crisp as far as a pixel can show it
        float flakeEdge = 0.012 + 0.06 * saturate(1.0 - octaves.y);
        float flake = smoothstep(0.17 - flakeEdge, 0.17 + flakeEdge, rockSurface + broad * 0.2) * wallGate * (1.0 - streak)
            * lerp(0.35, 1.0, smoothstep(0.8, 0.3, here.Body)) * FlakeStrength;

        rock = lerp(rock, FlakeColor, flake);

        //THE BEDS: a butte's are painted, cream and orange and deep red, its ledges the dark hard rock between; a pillar's
        //lower half is pale, and the others show theirs faintly. One colour a bed, its edge roughened.
        float strength = banded > 0.5 ? 0.9 : here.Kind > KIND_PILLAR - 0.5 ? 0.6 : abs(here.Kind - KIND_MESA) < 0.5 ? 0.35 : 0.15;
        float beds = banded > 0.5 ? bed * 3.0 : (worldPosition.y - OutbackLevelY) * 0.17;
        beds += rockSurface * 0.5 + here.Phase * 5.0;
        float into = frac(beds);
        float pale = lerp(0.86, 0.42, here.Body);    //the red beds are the old ones, at the foot
        float3 bedColor = lerp(BedColor(floor(beds), here, pale), BedColor(floor(beds) + 1.0, here, pale), smoothstep(0.82, 1.0, into));
        bedColor = lerp(bedColor, RockColorDeep * 1.4, banded * smoothstep(LEDGE_RUN - 0.06, LEDGE_RUN, frac(bed)) * step(here.Body, 0.999));
        rock = lerp(rock, bedColor * (0.7 + 0.6 * tone), strength * (1.0 - 0.7 * talus));

        rock = lerp(rock, VarnishColor, varnish);

        //EACH HAS A COLOUR OF ITS OWN, from a dark liver red to a pale orange, and a whaleback is granite, greyer than sandstone
        rock *= lerp(float3(0.80, 0.72, 0.70), float3(1.06, 1.14, 1.18), here.Tint);
        if (abs(here.Kind - KIND_WHALEBACK) < 0.5) rock = lerp(rock, dot(rock, float3(0.5, 0.4, 0.1)) * float3(1.0, 0.62, 0.42), 0.45);

        //THE SCREE: the plain's own red earth, streaked down the slope with the blocks that have come off the cliff, more of
        //them under it than at the foot
        [branch]
        if (talus * rockMask > 0.0)
        {
            float2 blockAt = worldPosition.xz * SCREE_SCALE;
            float blockPixels = saturate(1.4 - 4.5 * footprint * SCREE_SCALE);    //gone before a block is thinner than a quad, which drew its edge as dots
            float chute = GradientNoise2(bearing * 0.45);
            float size = 0.12 + 0.28 * saturate(0.4 + chute * 1.8);
            float away = Voronoi2(blockAt + GradientNoise2(blockAt * 0.7) * 0.5) + 0.35 * rockSurface;
            float round = saturate(1.0 - away * away / (size * size));
            float block = lerp(saturate(PI * size * size), saturate(round * 3.0), blockPixels);

            rock = lerp(SoilColor * (0.65 + 0.5 * saturate(0.5 + chute)), rock * 1.1, lerp(1.0, block, talus));
            scree = round * blockPixels * 0.7 * talus;
        }

        //THE HOLLOWS at a wall's foot: a band of shade whose top wanders with the broad field
        float caveTop = saturate(broad * 1.4 + 0.1) * 0.32 + rockSurface * 0.12;
        cave = smoothstep(caveTop, caveTop - 0.04, here.Body) * wallGate * (1.0 - banded);

        rock *= 1.0 - 0.7 * fissure * (1.0 - talus);
        rockSurface += stands * LAYER_STANDS - 0.25 * fissure * (1.0 - talus);
    }

    //--- The ground ----------------------------------------------------------------------------------
    //SPINIFEX: round tussocks spaced the way plants competing for water space themselves - a CELLULAR field,
    //warped at a third of the spacing (a raw Voronoi is a honeycomb) and the same field jittering the radius.
    float2 spinifexP = worldPosition.xz / SpinifexSpacing;
    float wander = GradientNoise2(spinifexP * 0.34 + 17.0);

    spinifexP += float2(wander, wander * 0.62 - 0.31) * 1.15;

    float patch = saturate(GradientNoise2(worldPosition.xz * 0.035 + 31.4) * 2.8 + 0.15);
    float tussockRadius = SpinifexCover * patch * (0.28 + wander * 0.14);
    float present = saturate(tussockRadius * 12.0);

    //The RIM is band-limited, not the tussock, and the field fades to its own AVERAGE cover, not to bare sand
    float aa = min(footprint / SpinifexSpacing, 0.35);
    float detail = saturate(1.0 - footprint * 2.5 / SpinifexSpacing);
    float cellDistance = Voronoi2(spinifexP);

    //RAGGED, not round: a fine noise frays each tussock's outline
    const float frayFrequency = 2.4;
    cellDistance += GradientNoise2(worldPosition.xz * frayFrequency) * 0.16 * saturate(1.0 - footprint * frayFrequency * 2.0);

    float tussock = (1.0 - smoothstep(tussockRadius - 0.14 - aa, tussockRadius + 0.05 + aa * 2.0, cellDistance)) * present;
    float hummock = lerp(saturate(PI * tussockRadius * tussockRadius), tussock, detail);

    //The shade a tussock throws on the sand round its foot - a ring rather than a cast shadow
    float ringRadius = tussockRadius + 0.09;
    float ring = lerp(saturate(PI * ringRadius * ringRadius) * present,
        (1.0 - smoothstep(tussockRadius, tussockRadius + 0.18 + aa * 2.0, cellDistance)) * present, detail);

    float tip = 1.0 - smoothstep(0.0, tussockRadius * 0.9 + aa, cellDistance);
    float3 tussockColor = SpinifexColor * lerp(0.95, 1.15, lerp(0.5, tip, detail));

    //THE TUSSOCK IS A DOME, (1 - x^2)^2: round over the top and meeting the sand with no crease
    float domeReach = saturate(cellDistance / max(tussockRadius + 0.03, 1e-3));
    float dome = saturate(1.0 - domeReach * domeReach);
    dome *= dome * present;

    float3 soil = lerp(SoilColor, SoilColorPale, saturate(broad * -1.7 + 0.5));

    //The grain: one hash per pixel over a fine lattice, gone within a few units
    float grainFade = saturate(1.0 - footprint * 90.0);
    soil *= 1.0 + NoiseHash22(floor(worldPosition.xz * 45.0)).x * 0.20 * grainFade;
    soil *= 1.0 - 0.3 * saturate(ring - hummock);

    //The crust and the mottle (#776): see GroundDetail above. Never on a tussock, never on the rock
    //Gone once a plate is under CRUST_PIXELS pixels: past it the network is an even texture, and every pixel of it was a
    //cellular field and four noises (computed out to a plate in three pixels it cost a low lens over the plain 0.7 ms)
    float platePixels = 1.0 / max(footprint * CRACK_SCALE, 1e-5);
    float crustSeen = saturate(platePixels / CRUST_PIXELS - 1.0) * GroundDetail * (1.0 - rockMask);
    [branch]
    if (crustSeen > 0.0)
    {
        float bare = 1.0 - hummock;

        //Mottled lighter and darker over a few metres, as the references' earth is
        soil *= 1.0 + 0.13 * GradientNoise2(worldPosition.xz * 0.23 + 5.3) * crustSeen;

        //The crust cracked into plates, in patches (a sheltered stretch keeps its crust, a trodden one has none)
        float crustPatch = smoothstep(-0.15, 0.15, GradientNoise2(worldPosition.xz * 0.07 + 11.0));
        float warp = GradientNoise2(worldPosition.xz * 0.9);
        float2 plateAt = worldPosition.xz * CRACK_SCALE + float2(warp, 0.6 - warp * 0.8) * 0.35;
        float crackWidth = CRACK_WIDTH + footprint * CRACK_SCALE * 0.7;
        float crack = (1.0 - smoothstep(crackWidth * 0.4, crackWidth, VoronoiEdge2(plateAt))) * crustPatch * crustSeen * bare;
        soil *= 1.0 - CRACK_DEPTH * crack;
    }

    float3 ground = lerp(soil, tussockColor, hummock);

    //--- Normal and colour -----------------------------------------------------------------------------
    //ONE height field for the fine relief and ONE perturbation off it, the two reliefs lerped by the rock mask
    float relief = lerp(dome * detail * SpinifexRelief, rockSurface * RockRelief + scree, rockMask);
    float3 normal = PerturbNormalFromHeight(baseNormal, worldPosition, relief);

    float3 albedo = lerp(ground, rock, rockMask * (1.0 - 0.45 * talus));

    //Shading in the gullies, independent of the sun: the cheapest ambient occlusion there is, deeper where `rib`
    //is high. The hollows at the foot take their shade here too.
    albedo *= lerp(1.0, (0.70 + 0.38 * saturate(0.5 - rib * 0.6 + rockSurface * 1.4)) * (1.0 - cave * CaveShade),
        rockMask);

    //--- Lighting ------------------------------------------------------------------------------------
    float sunlight = CloudSunlight(worldPosition, SunDirection);

    //The sun's cast shadows: the map (the island, the gun and the bank on the spinifex near the lens) and the
    //formations' own, baked over the whole land. Where both hold one shadow they agree, so the darker one wins.
    float landShadow = TerrainSunShadow(worldPosition.xz);

    [branch]
    if (ShadowStrength > 0.0)
        landShadow = min(landShadow, SunShadow(worldPosition, baseNormal, SunDirection));

    sunlight *= landShadow;

    float ndotl = saturate(dot(normal, SunDirection));

    //Hemisphere sky light: up-facing ground takes the zenith, faces turned to the skyline take the horizon
    //by the slope they are part of as much as by their own: a bump on a wall or a block on the scree sees no more of the
    //bright skyline than what it stands on, and lit by its own normal alone every edge in the shade glowed
    float facing = lerp(normal.y, baseNormal.y, rockMask * (0.5 + 0.5 * saturate(talus * 4.0)));
    float3 skyAmbient = lerp(HorizonColor, ZenithColor, saturate(facing * 0.5 + 0.5));

    //The bounce off the lit sand onto the faces turned towards the ground (the walls take it, the plain none)
    float3 bounce = SunColor * saturate(SunDirection.y + 0.2) * SoilColorPale * SoilBounce
        * saturate(1.0 - facing) * (1.0 - ndotl * sunlight);

    float3 color = albedo * (skyAmbient * AmbientStrength + SunColor * ndotl * sunlight + bounce);

    //The varnish glint, gated on the varnish, the rock mask and the sun's own reach
    float3 halfway = normalize(SunDirection + towardsEye);
    float gloss = pow(saturate(dot(normal, halfway)), 34.0);

    color += SunColor * gloss * VarnishGloss * varnish * rockMask * ndotl * sunlight;

    //--- The air -------------------------------------------------------------------------------------
    //AN EXTINCTION BY DISTANCE, and nothing else (#967). The light from a surface falls off as exp(-d / HazeDistance)
    //and what replaces it is the AIR: the colour the dome is drawn at the skyline (FarSkyAt(0) - what a horizontal
    //ray of endless air looks like, which is exactly what the haze tends to), leaned towards the dust's own hue by
    //DustStrength. What it replaced reached a pale murk by 480 units whatever stood there: every formation past it
    //came out the same light grey-pink, about twice the plain's brightness and with its red gone (measured,
    //(151,137,138) against (128,59,42) under dome 13), and the far ones, carried on by the far fade to the sky drawn
    //BEHIND them, stood up as pale "hats" against it. Now a far formation keeps its own colour and shading to the
    //far ring, darker than the skyline behind it, and only the last stretch dissolves into the sky (FarFadeToSky).
    //
    //THE AIR IS FAR BRIGHTER THAN THE GROUND, so a few hundredths of it veil the red plain (#1123): the skyline is HDR
    //sky and the plain a dark red reflectance. At HazeDistance 3000 the plain 300 units out was a tenth air and read as
    //a pale fog lying on it (its saturation 0.34-0.41 in the intro's wide shot, against 0.59-0.65 with no air at all),
    //where every reference keeps the plain red to the horizon. So HazeDistance is a dry air's, long, and the paling at
    //the skyline is left to the last fade.
    //
    //NOTHING HERE MOVES. A "heat shimmer" once added gradient noise of the view ray to the haze, sliding upwards with
    //the clock: blotches up to 11 levels of 255 paler over the whole middle plain, fixed to the lens's directions
    //rather than to the ground, so a moving lens saw them creep along it - the "strange low pale fog" of #1123. A real
    //shimmer bends the far horizon line by a pixel or so, which a surface's colour cannot do, so there is none here:
    //one belongs to a pass that reads the frame already drawn (#1135).
    //
    //The air's colour is the sky's at the horizon, never the HorizonColor uniform: that one is an average over the
    //dome's bottom fifth, the sun's tint, which under some domes is a colour the dome never draws above the skyline.
    //
    //The ROCK's air is the sky drawn BEHIND it rather than the skyline's: the classic aerial-perspective shortcut, and
    //the one that keeps a far formation from standing paler than the sky over the skyline (the skyline's band is the
    //brightest sky there is, and a formation 1 200 units out hazed towards it measured paler than the sky round it).
    //The plain stays on the skyline's, and the two meet where the rock mask fades out over the apron, at the foot,
    //where the two directions are the same within a degree.
    const float3 luminanceWeights = float3(0.2126, 0.7152, 0.0722);
    bool farSky = FarFade.y > FarFade.x;
    float3 skyline = farSky ? FarSkyAt(0.0) : HorizonColor;
    if (rocky && farSky)
        skyline = lerp(skyline, FarSkyAt((worldPosition.y - CameraPosition.y) / max(dist, 1e-3)), rockMask);

    float3 dust = HazeTint * (dot(skyline, luminanceWeights) / max(dot(HazeTint, luminanceWeights), 1e-3));
    float3 air = lerp(skyline, dust, DustStrength);

    float haze = 1.0 - exp(-dist / HazeDistance);

    color = lerp(color, air, haze);

    //THE LAST FADE: the plain takes the far field's (FarFadeToSky, from HorizonHazeDistance to FarField.FAR_FADE_END),
    //which is what hides its edge. Begun at the far field's usual 600 it laid a pale band a couple of degrees deep along
    //the skyline of every raised lens; begun at 1000 it is the thin pale strip a flat horizon has (#1123). The ROCK
    //takes its own, longer one, towards the same sky. A formation standing above the skyline fades into the sky drawn
    //BEHIND it, which over a pale skyline is what made the far ones pale ghosts, so it holds its own colour to
    //ROCK_FADE_START and is gone by ROCK_FADE_END, inside the distance the discs are laid out to
    //(OutbackRockDiscs.SEARCH_RADIUS). Blended by the rock mask, so where a disc's own plain meets the grid's at the
    //footprint's edge (no rock) the two are the same colour.
    float3 plainFaded = FarFadeToSky(color, worldPosition);

    [branch]
    if (rocky && rockMask > 0.0 && FarFade.y > FarFade.x)
    {
        float3 toPixel = worldPosition - CameraPosition;
        float3 rockFaded = lerp(color, FarSkyAt(toPixel.y / max(dist, 1e-3)), smoothstep(ROCK_FADE_START, ROCK_FADE_END, dist));
        plainFaded = lerp(plainFaded, rockFaded, rockMask);
    }

    return plainFaded;
}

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

//--- The bake of the shapes (#1227) ----------------------------------------------------------------------
//One quad a footprint into its tile of the atlas, the instance its mesh is drawn by: see RockShapes.
struct ShapeBakeOutput
{
    float4 Position : SV_POSITION;
    float2 World : TEXCOORD0;
};

ShapeBakeOutput OutbackShapeBakeVS(float2 corner : POSITION0, float4 placement : TEXCOORD1, float4 size : TEXCOORD2,
    float4 formation : TEXCOORD3, float4 tile : TEXCOORD4)
{
    //The whole tile, its gutter included: there the disc goes on a little past its own edge, as the land does
    float2 disc = corner * (tile.z / (tile.z - RockShapesTexel));
    float2 along = placement.zw;
    float2 at = tile.xy + corner * tile.z;

    ShapeBakeOutput output;
    output.World = placement.xy + along * (disc.x * size.x) + float2(-along.y, along.x) * (disc.y * size.y);
    output.Position = float4(at.x * 2.0 - 1.0, 1.0 - at.y * 2.0, 0.0, 1.0);

    return output;
}

//What the rock is dressed by, the atlas' blue and alpha
float4 OutbackShapeBakePS(ShapeBakeOutput input) : COLOR
{
    RockPoint rock = OutbackHeight(input.World).Rock;
    float mask = smoothstep(0.03, 0.30, rock.Shape);

    return float4(0.0, 0.0, rock.Rib, mask < 1.0 ? mask : 1.0 + rock.Body);
}

//The land's slope along one axis of the world (BakeAxis, SHAPE_SPAN long), the atlas' red and then its green. ⚠ A draw of its own for each:
//OpenGL ES gives a program 32 registers, and the land at two points is all that goes into them
float2 BakeAxis;

float4 OutbackShapeSlopePS(ShapeBakeOutput input) : COLOR
{
    float ahead = OutbackHeight(input.World + BakeAxis).Height;

    return (ahead - OutbackHeight(input.World - BakeAxis).Height) / (2.0 * SHAPE_SPAN);
}

technique OutbackShapeBake
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL OutbackShapeBakeVS();
        PixelShader = compile PS_SHADERMODEL OutbackShapeBakePS();
    }
};

technique OutbackShapeSlope
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL OutbackShapeBakeVS();
        PixelShader = compile PS_SHADERMODEL OutbackShapeSlopePS();
    }
};

//--- The bake of the sun (#967) -------------------------------------------------------------------------
//Two passes over a square of the world round the arena, once per sun. The first lays down how high the land stands over the
//plain's level (OutbackHeights); the second walks a ray from each texel towards the sun over that, and what comes back is how
//much of the sun reaches it, soft at the edge (the clearance angle over the distance, the usual soft-shadow march). The marched
//distances crowd near the start, where the land's own relief decides; the walk ends where the ray clears the
//tallest thing the lattices can raise, or BAKE_MAX_REACH. (The ray walked the height field itself until #1227: forty-nine
//evaluations of the land a texel, and more registers than OpenGL ES has.)
#define BAKE_STEPS 48
#define BAKE_MAX_REACH 640.0
#define BAKE_LIFT 0.3
#define BAKE_SOFTNESS 22.0

texture LandHeights;
sampler LandHeightsSampler = sampler_state
{
    Texture = <LandHeights>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = NONE;
    AddressU = Clamp;
    AddressV = Clamp;
};

//Over the plain's level, where a half float is finest (0.03 at a crown)
float BakedHeight(float2 p)
{
    return tex2Dlod(LandHeightsSampler, float4((p - BakeArea.xy) / BakeArea.z, 0.0, 0.0)).r;
}

float4 OutbackSunBakeVS(float4 position : POSITION0) : SV_POSITION
{
    return position;
}

float4 OutbackHeightsPS(float4 screen : SV_POSITION) : COLOR
{
    float height = OutbackHeight(BakeArea.xy + screen.xy * BakeArea.w * BakeArea.z).Height - OutbackLevelY;

    return float4(height, height, height, 1.0);
}

float4 OutbackSunBakePS(float4 screen : SV_POSITION) : COLOR
{
    float2 uv = screen.xy * BakeArea.w;
    float2 p = BakeArea.xy + uv * BakeArea.z;
    float start = BakedHeight(p) + BAKE_LIFT;

    float across = max(length(BakeSun.xz), 1e-3);
    float2 toward = BakeSun.xz / across;
    float rise = BakeSun.y / across;

    float top = PlainRelief + RockHeight * max(ClusterHeight, ROCK_TALLEST) + OutcropHeight;
    float reach = clamp((top - start) / max(rise, 0.05), 1.0, BAKE_MAX_REACH);

    float lit = 1.0;

    [loop]
    for (int i = 1; i <= BAKE_STEPS; i++)
    {
        float s = reach * pow(i / (float)BAKE_STEPS, 1.6);
        float clearance = start + rise * s - BakedHeight(p + toward * s);

        lit = min(lit, saturate(BAKE_SOFTNESS * clearance / s));
    }

    return float4(lit, lit, lit, 1.0);
}

technique OutbackHeights
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL OutbackSunBakeVS();
        PixelShader = compile PS_SHADERMODEL OutbackHeightsPS();
    }
};

technique OutbackSunBake
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL OutbackSunBakeVS();
        PixelShader = compile PS_SHADERMODEL OutbackSunBakePS();
    }
};

//--- The height probe (#590) ----------------------------------------------------------------------------

//TerrainMirror.Outback's field, for the Testbed's mirrorcheck (see HeightProbe.fxh).
#define HEIGHT_PROBE_MIRRORED(p) OutbackHeight(p).Height
#include "HeightProbe.fxh"
