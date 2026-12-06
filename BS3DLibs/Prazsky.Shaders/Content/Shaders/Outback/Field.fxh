//Outback.fx's land (#1317): which kind of formation stands where, each formation's roll, outline and shape (FormOf,
//RockAt), the plain (PlainHeight) and OutbackHeight over both. TerrainMirror computes it again on the CPU.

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

#include "../Rocks.fxh"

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
