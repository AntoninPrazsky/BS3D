//Meadow.fx's field as it is lit (#1317): the grass and the flowers, the water's surface, the lily pads, the brook's
//pebbles and the cuts, all in MeadowField, the one body every ground program of the meadow shades with.

//How far the grass is stretched ALONG the wind, and the gain that carries fBm to the amplitude the two
//crossed sines here used to have. Its own values rather than the savanna's, though both start at the same
//figures: this is a lush lawn where that is dry veld, and the two scenes are meant to differ. See the
//savanna's copy for what each number is answering.
static const float GRASS_COMB_STRETCH = 2.6;
static const float GRASS_FBM_GAIN = 5.0;
//The blades seen from the side (GrassStrokes): this many strokes across, in the coarser of their two octaves, to one
//grass feature of the relief (GrassReliefFrequency): at its 2, 96 to the unit
static const float GRASS_STROKE_FREQUENCY = 48.0;

//The blades' silhouettes to a unit of ground by the lens (#1340, Blades.fxh), what the sward under them hides per unit of the
//view's run over the ground, off the blades' own rolls: 128 blades to the unit, BLADE_WIDTH x 0.926 at the root tapering
//to a point (0.556 of it on the mean), BLADE_HEIGHT x 0.799 x 1.056 tall, both shrunk by their presence (0.869 of it
//squared), and seen at any yaw across 2/pi of their width: 128 x 0.0370 x 0.556 x 0.519 x 1.056 x 0.869 x 0.637
static const float SWARD_COVER = 0.8;

//The rosettes' form (#127), as fractions of a flower's own world size: how high a petal domes, how much
//the golden eye rises over the petals, and how hard the grass darkens in the contact ring just outside
//the rim. The flowers' fabric rather than a mood — the mood dials (density, spacing, size) stay on the
//config — and the heights are fractions so a big rosette is proportionally domed rather than uniformly.
static const float FLOWER_PETAL_RELIEF = 0.20;
static const float FLOWER_EYE_RELIEF = 0.16;
static const float FLOWER_CONTACT_SHADOW = 0.22;
//The flowers' drifts (#609): a patch of this many world units is mostly one of FLOWER_SPECIES kinds
static const float FLOWER_PATCH = 16.0;
static const float FLOWER_SPECIES = 5.0;
//Their sizes (#609's third round), against the species' own: the smallest and the largest a flower rolls, the roll
//cubed so most are small and a few big - see where it is rolled
static const float FLOWER_SMALLEST = 0.3;
static const float FLOWER_LARGEST = 1.3;
//The small flowers under them (#609's third round): one to a cell this many world units across, this big (a radius,
//world units), and in a drift this much denser than the rosettes are
static const float SMALL_FLOWER_SPACING = 0.8;
static const float SMALL_FLOWER_RADIUS = 0.075;
static const float SMALL_FLOWER_DENSITY = 2.0;

//A BIG FLOWER (#1340): one to each FlowerSpacing cell that carries one, every roll of it off the cell's integer seed and read
//at the cell's middle, so the rosette the field paints (MeadowField) and the flower standing over it near the lens on High
//and Ultra (Flowers.fxh) are one flower. Read at the middle and not at the pixel, so no rosette is cut by a drift's edge or
//split between two patches' kinds, as one read pixel by pixel was where an edge crossed it.
struct MeadowFlower
{
    HASH seed;         //the cell's own (a clover's florets roll on it)
    float present;     //1 where the cell carries one, before the path and the cut take it away
    float species;     //0 oxeye daisy, 1 buttercup, 2 poppy, 3 cornflower, 4 clover
    float petalCount;
    float petalShape;  //the power that rounds a petal's lobe; 0, the clover, a round head of florets
    float eyeShare;    //the eye's radius, a share of the flower's
    float rotation;
    float size;        //its radius, a share of the cell
    float2 centre;     //where it stands in the cell, a share of it
    float shade;       //its petals' own shade
};

//How thick the flowers stand here (#609): drifts that swell and thin over tens of metres, 0..1. Read at a big flower's cell
//middle, the small flowers' pixel and the butterflies' cell, so all three thicken together
float MeadowFlowerDrift(float2 at)
{
    return saturate(CloudNoise(at * 0.045 + 3.7) * 0.5 + 0.5);
}

MeadowFlower MeadowFlowerIn(float2 cell)
{
    MeadowFlower flower;
    float2 middle = (cell + 0.5) * FlowerSpacing;

    //IN DRIFTS AND BY SPECIES (#609). The owner: the flowers are boring and they repeat - one rosette formula,
    //evenly sown. A meadow's flowers come in patches, and a patch is mostly one kind. So the density swells and
    //thins over tens of metres (a drift field), and every FLOWER_PATCH-wide patch has its own species, which
    //two flowers in five ignore for a neighbour's - the edges of patches mix, as a real meadow's do.
    float drift = MeadowFlowerDrift(middle);
    float density = FlowerDensity * (0.35 + 2.4 * drift * drift);
    //Every roll of a flower comes off two words of its cell's integer seed (#674): Hash21, which this rolled on, repeats
    //exactly every 50 x 100 cells on whole-number cells, so the flowers' layout came back in the same arrangement.
    flower.seed = HashCell(cell);
    HASH seed2 = HashSalt(flower.seed, 1u);
    flower.present = step(1.0 - density, HashBits(flower.seed, 0u, 12u));

    float patchSpecies = floor(HashUnit(HashSalt(HashCell(floor(middle / FLOWER_PATCH)), 41u)) * FLOWER_SPECIES);
    float ownSpecies = floor(HashBits(flower.seed, 12u, 8u) * FLOWER_SPECIES);
    float species = HashBits(flower.seed, 20u, 6u) < 0.4 ? ownSpecies : patchSpecies;
    flower.species = species;

    //Per-flower character: the species' petal count, petal shape and size, then the cell hash's own variation.
    //0 oxeye daisy: many thin white rays round a big yellow eye. 1 buttercup: five round glossy yellow petals.
    //2 poppy: four broad red petals round a black eye, the biggest. 3 cornflower: ragged blue rays. 4 clover: a
    //round pink-purple head of florets and no petals at all.
    flower.petalCount = species < 0.5 ? 13.0 : (species < 1.5 ? 5.0 : (species < 2.5 ? 4.0 : (species < 3.5 ? 9.0 : 1.0)));
    flower.petalShape = species < 0.5 ? 2.2 : (species < 1.5 ? 0.6 : (species < 2.5 ? 0.35 : (species < 3.5 ? 3.0 : 0.0)));
    float speciesSize = species < 0.5 ? 1.0 : (species < 1.5 ? 0.75 : (species < 2.5 ? 1.35 : (species < 3.5 ? 0.85 : 0.6)));
    flower.eyeShare = species < 0.5 ? 0.38 : (species < 1.5 ? 0.22 : (species < 2.5 ? 0.26 : (species < 3.5 ? 0.24 : 0.0)));
    flower.rotation = HashBits(flower.seed, 26u, 6u) * 6.2831853;

    //MOSTLY SMALL, A FEW BIG (#609's third round). The owner: the flowers are too big for what stands round them;
    //the big ones can stay, but most should be smaller, or small. The roll is cubed, so half the flowers are under a
    //quarter of the old middle size's worth above FLOWER_SMALLEST and one in ten reaches past three quarters of the
    //range; the largest are the largest they ever were (0.7 to 1.3 of the species' size, evenly, until then).
    float sizeRoll = HashBits(seed2, 0u, 10u);
    flower.size = min(FlowerSize * speciesSize
        * (FLOWER_SMALLEST + (FLOWER_LARGEST - FLOWER_SMALLEST) * sizeRoll * sizeRoll * sizeRoll), 0.45);

    //The centre may only wander in [size, 1-size], so the whole flower stays inside its cell and no petal
    //is cut off by the cell edge (the flower is only evaluated within its own cell's fraction).
    flower.centre = flower.size + float2(HashBits(seed2, 10u, 8u), HashBits(seed2, 18u, 8u)) * (1.0 - 2.0 * flower.size);
    flower.shade = 0.9 + 0.2 * HashBits(seed2, 26u, 6u);
    return flower;
}

//Its petals' colour at a point of its cell (`within`, a share of the cell): the species', its own shade, and a clover's
//florets each their own
float3 MeadowFlowerPetal(MeadowFlower flower, float2 within)
{
    float species = flower.species;
    float3 petal = species < 0.5 ? float3(0.96, 0.96, 0.92)
        : (species < 1.5 ? float3(0.98, 0.82, 0.10)
        : (species < 2.5 ? float3(0.86, 0.09, 0.05)
        : (species < 3.5 ? float3(0.22, 0.34, 0.92)
        : float3(0.78, 0.36, 0.62) * (0.8 + 0.4 * HashUnit(HashSalt(flower.seed, 2u + HASH_SALT(dot(floor(within * 40.0), float2(1.0, 40.0)))))))));
    return petal * flower.shade;
}

//And its eye's
float3 MeadowFlowerEye(MeadowFlower flower)
{
    float species = flower.species;
    return species < 0.5 ? float3(0.98, 0.74, 0.12)
        : (species < 1.5 ? float3(0.80, 0.78, 0.20)
        : (species < 2.5 ? float3(0.05, 0.04, 0.05)
        : float3(0.14, 0.12, 0.45)));
}

//Its outline (#127): how far its petals reach from its middle in the direction of `delta` (a share of the cell), and its
//petalCount rounded lobes there. |cos(N*angle/2)| makes N lobes and, being even in the angle, stays continuous across the
//atan2 seam; the power rounds the petals out. A clover head has no petals: petalShape 0 makes the lobes a flat 1, a round
//head, and its floret texture is MeadowFlowerPetal's
float MeadowFlowerEdge(MeadowFlower flower, float2 delta, out float lobes)
{
    float angle = atan2(delta.y, delta.x);
    lobes = flower.petalShape > 0.0 ? pow(abs(cos(flower.petalCount * (angle + flower.rotation) * 0.5)), flower.petalShape) : 1.0;
    return flower.size * (flower.petalShape > 0.0 ? 0.34 + 0.66 * lobes : 0.8);
}

//Its colour at a point of its cell (`within`): the face of a petal against its rim (#127), a cheap occlusion gradient - the
//face keeps its colour, the scalloped rim falls into shade (petalProfile, 1 at the middle to 0 at the rim) - and the eye
//brightening at its very centre (eyeDome) where it owns the point (centreMask), so a rosette reads as a form even where the
//light is flat
float3 MeadowFlowerColor(MeadowFlower flower, float2 within, float petalProfile, float eyeDome, float centreMask)
{
    float3 color = MeadowFlowerPetal(flower, within) * (0.80 + 0.28 * petalProfile);
    return lerp(color, MeadowFlowerEye(flower) * (0.9 + 0.35 * eyeDome), centreMask * step(0.001, flower.eyeShare));
}

#include "../Grass.fxh"

//THE POND FROM LOW DOWN (#1405; the owner, of the play view behind the gun: "bluer"). There the lens meets the water at one to
//three degrees, over half of what is seen is reflection, and the low end of that is the light rig's HorizonColor: the average
//of the dome's bottom fifth, which nobody sees and which is brown under the meadow's blue dome (Mars's trap, FarField.fxh).
//Half and half with the zenith's blue it is grey, with a cloud in the water or without. So a low look at the pond mirrors the
//dome as it is DRAWN over the skyline (FarSkyAt), and a share of the clouds is left out: seen edge on, the water mirrors only
//the lowest strip of the sky, where the deck closes up, and they lay over it as one white sheet. Whole while the look's sine is
//under POND_LOW_WHOLE, gone at POND_LOW_GONE, so from above the pond is as it was, and from the bank its far end alone turns;
//and none of it under a closed deck (CloudCoverageBias: up to 0.3 for the skies with holes in them, 0.72 for the storm's lid
//and 0.85 for the overcast's), where there is no blue to mirror. MeadowPondColourTests holds the figures.
static const float POND_LOW_WHOLE = 0.1;
static const float POND_LOW_GONE = 0.22;
static const float POND_LOW_CLOUD_OUT = 0.4;
static const float POND_LID_FROM = 0.3;
static const float POND_LID_WHOLE = 0.7;

//THE WATER'S SURFACE (#609): mostly the sky it mirrors - more of it towards grazing, the Fresnel every still water has -
//broken by ripples and glinting where they face the sun. The pond (still = 1) lies still but for the wind's cat's-paws,
//and at the mouth the one eases into the other (#970: the brook's current carried into the pond).
//DOWNSTREAM IS DOWN THE BROOK'S OWN COURSE, from its spring on the hill to the pond (#979). The running ripples scroll in
//the brook's coordinates, `flow` = (distance out, lateral off its centreline), towards smaller distance, so they follow
//every bend; until then they ran radially, across the water wherever the course bent. In those coordinates each layer
//scrolls at one speed, so the pattern never shears however long the scene runs. Two layers: a slow one, and a fast one
//drawn out along the flow that takes over where the water falls steeply (`steep`, 0..1), with white streaks of foam in
//it - a brook coming down a hillside reads as running downhill by its speed and its white. Answers the reflection with
//its glint, the Fresnel and the foam's cover; what shows through the rest is the caller's, the cut's bed (#892).
float3 WaterReflection(float3 worldPosition, float3 toCamera, float still, float2 flow, float steep, float sunlight,
                       out float fresnel, out float foam)
{
    float2 slope = 0.0;
    foam = 0.0;
    [branch]
    if (still < 1.0)
    {
        //Each layer only where it shows: `steep` is one value over whole stretches of the brook (the fall per vertex), so
        //the branches hardly diverge
        float running = 1.0 - still;
        [branch]
        if (steep < 1.0)
        {
            float2 slow = float2(flow.x * 1.6 + MeadowTime * 1.2, flow.y * 1.6);
            slope = float2(GradientNoise2(slow), GradientNoise2(slow * 1.7 + 4.2)) * (0.18 * (1.0 - steep) * running);
        }
        [branch]
        if (steep > 0.0)
        {
            float2 fast = float2(flow.x * 0.9 + MeadowTime * 3.8, flow.y * 2.8);
            float2 fastSlope = float2(GradientNoise2(fast), GradientNoise2(fast * 1.7 + 4.2));
            slope += fastSlope * (0.3 * steep * running);
            foam = smoothstep(0.3, 0.6, fastSlope.x + 0.5 * fastSlope.y) * steep * running;
        }
    }
    [branch]
    if (still > 0.0)
    {
        //Fine and faint: at 0.05 of slope a unit across, the first pond read as a choppy grey sheet from the bank
        float2 stillDomain = worldPosition.xz * 2.4 - WindDirection * MeadowTime * 0.5;
        slope += float2(GradientNoise2(stillDomain), GradientNoise2(stillDomain * 1.9 + 7.1)) * (0.018 * still);
    }
    float3 waterNormal = normalize(float3(slope.x, 1.0, slope.y));
    float3 reflected = reflect(-toCamera, waterNormal);
    float3 sky = lerp(HorizonColor, ZenithColor, saturate(reflected.y * 2.0 + 0.45));

    //The pond from low down (above): the sky as it is drawn there. Nothing of it on the brook, eased in at the mouth
    float low = still * (1.0 - smoothstep(POND_LOW_WHOLE, POND_LOW_GONE, toCamera.y))
        * (1.0 - smoothstep(POND_LID_FROM, POND_LID_WHOLE, CloudCoverageBias));
    sky = lerp(sky, FarSkyAt(reflected.y), low);

    //AND THE CLOUDS IN IT (#609's third round): every reference pond mirrors the white cumulus over it, and the
    //sky here is one cloud plane the sky shader draws and the ground's shadows come from (Clouds.fxh) - so the
    //reflected ray crosses that same plane, and the cloud in the water is the cloud overhead. The weather layer
    //alone, two octaves; its lit colour is the sun's over the horizon's, without the sky shader's own shading.
    //Off the FLAT reflection, not the rippled one: the plane is ~200 up, so a lens near the ground crosses it
    //thousands of units out, and the ripple's few hundredths of slope moved that point by as much again from one
    //ripple cell to the next - a coherent cloud came out as per-pixel speckle. The ripples still move the sky
    //gradient and the glint; the cloud is the still water's. Faded in over the grazing angles rather than cut.
    float flatUp = toCamera.y;
    [branch]
    if (flatUp > 0.005)
    {
        float2 cloudAt = worldPosition.xz - toCamera.xz * ((CloudPlaneY - worldPosition.y) / flatUp);
        sky = lerp(sky, SunColor * 0.5 + HorizonColor * 0.55, CloudCover(cloudAt) * smoothstep(0.005, 0.04, flatUp) * (1.0 - POND_LOW_CLOUD_OUT * low));
    }
    sky *= float3(0.62, 0.72, 0.82);
    fresnel = 0.08 + 0.62 * pow(1.0 - saturate(dot(waterNormal, toCamera)), 4.0);
    float glint = pow(saturate(dot(reflected, SunDirection)), 180.0) * sunlight;
    return sky * fresnel + SunColor * glint * 2.0;
}

//The lily pads on the pond: a round leaf with its notch, one a cell where the pads grow (only off the shallow shelf, by
//`deep`), a few in flower. Answers the pad's cover and its colour. No derivative: the footprint is the caller's.
float LilyPad(float2 xz, float deep, float footprint, out float3 padColor)
{
    float lilies = smoothstep(0.05, 0.35, GradientNoise2(xz * 0.09 + 11.0)) * saturate(deep * 2.0);
    float2 padCell = floor(xz / LILY_SPACING);
    HASH padSeed = HashSalt(HashCell(padCell), 11u);
    HASH padSeed2 = HashSalt(padSeed, 1u);
    float padRadius = 0.28 + 0.14 * HashBits(padSeed, 0u, 8u);
    float2 padCentre = (float2(HashBits(padSeed, 8u, 8u), HashBits(padSeed, 16u, 8u)) - 0.5) * (1.0 - 2.0 * padRadius);
    float2 dp = frac(xz / LILY_SPACING) - 0.5 - padCentre;
    float padDistance = length(dp);
    float padAa = footprint / LILY_SPACING + 1e-4;
    float notchBearing = HashBits(padSeed, 24u, 8u) * 6.2831853;
    float2 notchDir = float2(cos(notchBearing), sin(notchBearing));
    float notch = step(0.0, dot(dp, notchDir))
        * (1.0 - smoothstep(padDistance * 0.2 - padAa, padDistance * 0.2 + padAa, abs(dp.x * notchDir.y - dp.y * notchDir.x)));
    float pad = (1.0 - smoothstep(padRadius - padAa, padRadius + padAa, padDistance)) * (1.0 - notch)
        * step(1.0 - 0.7 * lilies, HashBits(padSeed2, 0u, 12u));
    float bloom = (1.0 - smoothstep(padRadius * 0.35 - padAa, padRadius * 0.35 + padAa, padDistance))
        * step(0.85, HashBits(padSeed2, 12u, 8u));
    padColor = lerp(LILY_PAD * (0.8 + 0.4 * HashBits(padSeed2, 20u, 8u)), LILY_FLOWER, bloom);
    return pad;
}

//Noise.fxh's Voronoi2 with what a pebble needs of its cell besides: x = the distance to the nearest site (F1); y = that
//site's own 0..1, which names the pebble so each can be its own stone
float2 PebbleCell(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float best = 8.0, id = 0.0;

    [unroll]
    for (int y = -1; y <= 1; y++)
    {
        [unroll]
        for (int x = -1; x <= 1; x++)
        {
            float2 cell = float2(x, y);
            float2 h = NoiseHash22(i + cell);
            float2 toSite = f - (cell + 0.5 + 0.4 * h);
            float d = dot(toSite, toSite);

            id = d < best ? h.x * 0.5 + 0.5 : id;
            best = min(best, d);
        }
    }

    return float2(sqrt(best), id);
}

//One round pebble of a PebbleCell, its radius (cells) its own: how much of this point it covers in `at`, and its colour,
//pale on its crown and dark at its rim, its own tone, warm or grey. Where two sites stand close their pebbles meet along
//the border between their cells, as stones packed in a bed do.
float3 Pebble(float2 cell, float clods, out float at)
{
    float radius = 0.32 + 0.14 * frac(cell.y * 5.7);
    float r = cell.x / radius;
    at = 1.0 - smoothstep(0.85, 1.0, r);
    float crown = sqrt(saturate(1.0 - r * r));
    float tone = 0.55 + 0.9 * frac(cell.y * 3.1) + 0.2 * clods;
    float3 hue = lerp(float3(1.0, 0.9, 0.76), float3(0.86, 0.9, 0.96), frac(cell.y * 7.3));
    return PEBBLE * tone * hue * (0.35 + 0.65 * crown);
}

//The brook's bed (#979): it runs clear, and a clear stream shows a stony bed, not the pond's silt - sand with rounded
//pebbles in it, faded to their mean where a pebble is under a few pixels. Dry; the callers wet it as they wet the silt.
//No derivative: the footprint is the caller's.
float3 BrookPebbles(float2 xz, float footprint, float clods)
{
    float3 bed = BED_SAND * (0.85 + 0.3 * clods);

    //Pebbles in four cells of five, round: polygons packed one to every cell read as crazy paving
    float at;
    float2 pebble = PebbleCell(xz / PEBBLE_SPACING);
    float3 pebbleColor = Pebble(pebble, clods, at);
    bed = lerp(bed, pebbleColor, at * step(0.2, pebble.y));

    float resolved = saturate(1.6 - footprint / PEBBLE_SPACING * 2.0);
    return lerp(lerp(BED_SAND, PEBBLE, 0.6), bed, resolved);
}

//The camera grid's and the far ring's cuts (MeadowField): the island's hole, the far ring's inner square, and the
//hole the patch draws the brook and the pond in. brookLateral is the caller's, how far to the side of the brook xz
//stands. Where the scene supersamples (High and Ultra) the depth is laid first by these alone (MeadowDepth and
//MeadowReducedDepth, below) and the field's program then shades the whole ground on it, writing none (#1097); below
//that the ground is one pass with the one program, as it always was (TerrainGridCache).
//⚠ Every clip() of this ground belongs in here. One its program makes anywhere else, which the depth twin does
//not, leaves the twin's depth where no colour is written: on High and Ultra a hole, through which whatever was drawn
//before the ground shows (TerrainDepthTwinSourceTests fails on it). Below those tiers nothing would show it.
void MeadowCuts(float2 xz, float brookLateral)
{
    clip(length(xz) - IslandHoleRadius);
    FarRingClip(xz);
    float2 pondHole = xz - PondCentre;
    clip(dot(pondHole, pondHole) < POND_HOLE_RADIUS * POND_HOLE_RADIUS
        || (brookLateral < BROOK_HOLE_HALF && length(xz) < BROOK_HOLE_END) ? -1.0 : 1.0);
}

//THE GROUND A PLANT STANDS ON near the lens (#1340): the camera grid's triangle, and where the cut is drawn the cut eased
//onto it as the patch's vertices are. `bare` is 1 where nothing stands, by the water, on its gravel or on a bank too steep
//for turf (MeadowField's shore and earth), and `sunk` how far the cut lies under the field there (0 off the patch)
float StandingGround(float2 root, out float bare, out float sunk)
{
    bare = 0.0;
    sunk = 0.0;
    float weight = PatchWeight(root);
    float ground = CoarseGridHeight(root);
    [branch]
    if (weight > 0.0)
    {
        float uncut, water, brook;
        float carved = CarvedHeight(root, uncut, water, brook);
        float e = 0.15;
        float hx = TerrainHeight(root + float2(e, 0.0)) - TerrainHeight(root - float2(e, 0.0));
        float hz = TerrainHeight(root + float2(0.0, e)) - TerrainHeight(root - float2(0.0, e));
        bare = carved - water < 0.45 || (hx * hx + hz * hz) / (4.0 * e * e) > 1.0 ? 1.0 : 0.0;
        sunk = uncut - carved;
        ground = lerp(ground, carved, weight);
    }
    return ground;
}

//WHERE A BIG FLOWER STANDS UP near the lens on High and Ultra (#1340, Flowers.fxh), and the ground it stands on: not on the
//island's bank, the path and its verge, the tree's worn patch, the cut, the water or a bank too steep, each read at its root.
//ONE TEST FOR THE TWO: the field takes away near the lens the paint of exactly the flowers that stand and keeps the rest's,
//where a flower refused by one test and its paint taken by another went missing to the hand-over's end and came back there
bool MeadowFlowerStands(float2 root, float reach, out float ground)
{
    ground = 0.0;
    float lateral = abs(PathLateral(root));
    float treeDistance = distance(root, KnollCentre);
    float ragged = PATH_RAGGED * GradientNoise2(root * 0.9);
    [branch]
    if (length(root) < IslandHoleRadius + 0.6 + reach || lateral + ragged < PathWidth * 1.45
        || treeDistance + 2.0 * ragged < 0.5 * (TREE_BARE + TREE_WORN))
        return false;
    float bare, sunk;
    ground = StandingGround(root, bare, sunk);
    return bare <= 0.0 && sunk <= 0.05;
}

float4 MeadowField(float3 worldPosition, float3 worldNormal, float4 carve, bool detail, bool grid)
{
    //Cut the island's footprint out of the terrain (see IslandHoleRadius; 0, no island drawn, keeps it all), and the far
    //ring where the grid covers. And the camera grid and the far ring give way to the patch where the brook and the pond
    //are cut (#892): the patch reaches past this hole on every side, so nothing between them is left open. The patch
    //itself has NO clip: it never reaches the island or past the grid's far edge, and a program that can discard loses
    //the early depth test - every pixel of the patch hidden by a hill or by its own nearer bank was shaded in full.
    float brookLateral = abs(BrookLateral(worldPosition.xz));
    if (grid) MeadowCuts(worldPosition.xz, brookLateral);

    //What the patch's vertices said about the cut: how far into it this is, how far under the water, and the swale's sun
    float cut = saturate((carve.x - 0.04) / 0.2);
    float under = saturate(carve.y / 0.06);
    //The brook's shore (carve.w): its margin and its earth step, up to about BROOK_MARGIN_RISE + BROOK_STEP over its water,
    //bare of grass; and its flowers kept off only the wet ground near the water, so the swale's upper bank flowers as the
    //field does. The pond's whole crater goes without, as it did.
    float shore = carve.w * cut * (1.0 - smoothstep(0.24, 0.42, -carve.y)) * (1.0 - under);
    float flowerless = cut * lerp(1.0, 1.0 - smoothstep(0.5, 0.9, -carve.y), carve.w);

    float3 baseNormal = normalize(worldNormal);
    float footprint = length(fwidth(worldPosition.xz));
    //The blades seen from the side, which shade the grass further down (BLADES SEEN FROM THE SIDE): worked out here,
    //where little else is live yet, because their four anchors' noises are the program's widest point. The two
    //screen steps are for their footprint across the grain (GrassStrokeFootprint).
    float strokes = 0.0;
    if (detail)
    {
        strokes = GrassStrokes(worldPosition.xz, CameraPosition.xz - worldPosition.xz, baseNormal,
            normalize(CameraPosition - worldPosition),
            GrassReliefFrequency * GRASS_STROKE_FREQUENCY, ddx(worldPosition.xz), ddy(worldPosition.xz));
    }

    //Wildflowers: little rosettes rather than dots — a ring of petals around a bright eye, each with its
    //own petal count, size, rotation and colour. One per grid cell that draws one, faded against the
    //footprint so the distant meadow stays clean green instead of a shimmer. Evaluated BEFORE the normal
    //since #127: a flower is no longer only an albedo swap — it has a height of its own, and that height
    //goes through the very perturbation the grass relief rides.
    float2 cell = floor(worldPosition.xz / FlowerSpacing);
    float2 within = frac(worldPosition.xz / FlowerSpacing);

    //This cell's big flower (MeadowFlowerIn), and the drift and the patch at this pixel, which the small flowers under it
    //and the tint they leave far off are read by
    MeadowFlower flower = MeadowFlowerIn(cell);
    float present = flower.present;
    float species = flower.species;
    float driftField = MeadowFlowerDrift(worldPosition.xz);
    float patchSpecies = floor(HashUnit(HashSalt(HashCell(floor(worldPosition.xz / FLOWER_PATCH)), 41u)) * FLOWER_SPECIES);

    //The footpath (#609): trodden dirt down the middle, a verge of worn short grass either side, both with a
    //ragged edge. No flower grows on it.
    //
    //ONLY NEAR THE LINE, and exactly so. The edge is ragged by PATH_RAGGED of a noise that never leaves ±1 (the
    //bound of GradientNoise2 over every gradient its hash can deal, reached at a cell's centre), so a pixel further
    //from the line than the widest term's edge plus that amplitude comes out trodden 0 and verge 0 whatever the
    //noise says - and its noise is not evaluated. The path and the brook cross a sliver of the field and their
    //three noises ran on every pixel of it: measured on the APU (Toadstool, retired in #649; 1600x900) the path cost 0.61 ms at Low
    //and the brook 0.38, most of the meadow's 12 % rise with #609, and this branch and the brook's took 0.50 of it
    //back (1.02 at High; "What #609 costs on the APU" in docs/scenes.md). The dirt's grain rides in the same
    //branch, since it is only ever mixed in by trodden.
    float lateral = abs(PathLateral(worldPosition.xz));
    float treeDistance = distance(worldPosition.xz, KnollCentre);
    float trodden = 0.0, verge = 0.0, dirt = 1.0;

    [branch]
    if (lateral < max(PathWidth * 1.9, PathWidth * 0.5 + 0.15) + PATH_RAGGED || treeDistance < TREE_WORN + 2.0 * PATH_RAGGED)
    {
        float ragged = PATH_RAGGED * GradientNoise2(worldPosition.xz * 0.9);
        trodden = 1.0 - smoothstep(PathWidth * 0.5 - 0.15, PathWidth * 0.5 + 0.15, lateral + ragged);
        verge = 1.0 - smoothstep(PathWidth, PathWidth * 1.9, lateral + ragged);

        //Where it arrives (#609's third round): the ground under the old tree on the knoll, trodden bare round the
        //foot where walkers stop and sit, worn round that - more ragged than the path, as a patch is
        trodden = max(trodden, 1.0 - smoothstep(TREE_BARE - 0.4, TREE_BARE + 0.4, treeDistance + 2.0 * ragged));
        verge = max(verge, 1.0 - smoothstep(TREE_BARE, TREE_WORN, treeDistance + 2.0 * ragged));
        dirt = 0.85 + 0.3 * GradientNoise2(worldPosition.xz * 2.3);
    }

    present *= 1.0 - verge;

    //The brook (#609) is cut into the field all the way from its spring to the pond (#892, #979): its water is a surface of
    //its own (MeadowWaterPS), and nothing of it is painted on the field. Until #979 it ran on, painted, past its groove to
    //the horizon - over the hills, uphill.
    present *= 1.0 - flowerless;

    //Where the flower stands up near the lens on High and Ultra (Flowers.fxh) its paint is not drawn under it, until its head
    //lies down on it (FlowerStand.z), where the two are one: by the same test of where it stands (MeadowFlowerStands), so no
    //flower is both or neither. Its distance is to its root at this pixel's height, not its ground's as the one standing
    //measures it: the two differ by a sliver at FlowerStand.z, where it lies flat on its paint either way, and the ground
    //unread (the compiler drops it) is three of the field's heights a pixel saved. Only where its paint reaches, its contact
    //ring (1.45 of its size) the farthest, so a rosette's pixels ask and not its whole cell's. DirectX only, as they are
    float size = flower.size;
    float2 delta = within - flower.centre;
    float radius = length(delta);
    float aa = fwidth(radius) * 1.5 + 1e-4;
#if !OPENGL
    float2 flowerRoot = (cell + flower.centre) * FlowerSpacing;
    [branch]
    if (FlowerStand.x > 0.0 && present > 0.0 && radius < 1.45 * size + aa
        && distance(CameraPosition.xz, flowerRoot) < FlowerStand.z)
    {
        float unread;
        [branch]
        if (MeadowFlowerStands(flowerRoot, flower.size * FlowerSpacing, unread))
            present *= step(FlowerStand.z, distance(CameraPosition, float3(flowerRoot.x, worldPosition.y, flowerRoot.y)));
    }
#endif

    //Its outline (MeadowFlowerEdge)
    float lobes;
    float petalEdge = MeadowFlowerEdge(flower, delta, lobes);
    float centreEdge = size * flower.eyeShare;

    //A small flower is lost to the pixel sooner than a big one, and fades sooner: the old size's flowers (a
    //quarter of the cell and up) keep the old fade, a cell wide in the footprint
    float resolvable = saturate(1.0 - footprint / (FlowerSpacing * saturate(0.35 + 2.5 * size)));

    float flowerMask = present * (1.0 - smoothstep(petalEdge - aa, petalEdge + aa, radius)) * resolvable;
    float centreMask = 1.0 - smoothstep(centreEdge - aa, centreEdge + aa, radius);

    //The rosette's own height (#127): each petal a dome — full mid-petal, falling to nothing at the
    //scalloped rim, dipping in the gaps between petals (the lobes term) — and the eye a raised boss over
    //them. In WORLD units like the grass relief it is summed with, so the perturbation's derivatives read
    //both as one surface; scaled by the flower's own world size, so a big flower is proportionally domed.
    //Zero by construction at the cell border (the profile dies at the rim, and the rim never reaches the
    //border), so the per-cell hashes cannot tear the height field where cells meet.
    float petalProfile = saturate(1.0 - radius / max(petalEdge, 1e-4));
    float eyeDome = 1.0 - smoothstep(0.0, centreEdge * 1.4, radius);
    float flowerRelief = present * resolvable * size * FlowerSpacing
        * (FLOWER_PETAL_RELIEF * petalProfile * (0.35 + 0.65 * lobes) + FLOWER_EYE_RELIEF * eyeDome);

    //How much of this pixel the rosette OWNS, for the grass texture below — 1 at the flower's centre,
    //falling to 0 at the scalloped rim (#283).
    //
    //⚠ THE SMOOTH PROFILE AND NOT flowerMask, AND THAT IS THE WHOLE CARE IN THIS FIX. The mask is
    //antialiased over `aa`, i.e. a pixel and a half — and this weight goes into a height field that
    //PerturbNormalFromHeight differentiates, so a mask-shaped falloff would put a pixel-wide step in the
    //DERIVATIVE and light a hard ring right around every rosette. That is the seam the fix has to avoid,
    //and it would have looked like a new bug rather than a botched fix for the old one. petalProfile is
    //linear in radius, so its derivative is bounded by 1/petalEdge and the crossover is invisible. It is
    //also the same profile the flower's own dome is built on, which is what makes the two complementary:
    //where the flower stands tallest the grass texture is gone entirely, and they trade off at the rim.
    //Zero at the cell border by the same construction that keeps flowerRelief zero there.
    float flowerCover = present * resolvable * petalProfile;

    //Fine grass texture tilts the normal — and the rosette tilts it with it, one height field through one
    //perturbation. The grass's share is FADED OUT under the rosette (#283): summed in flat, it put the
    //ground's own bumps and whatever the gust was doing at that point onto the petals, so a flower wore the
    //grass's shading with its dome added on top rather than catching the sun on its own shape. The comment
    //here claimed the latter and the code did the former — true only against the pre-#127 state, where a
    //flower had no height at all and was a pure albedo swap. The colour had always isolated itself
    //correctly (`lerp(grass, flowerColor, flowerMask)` replaces outright); this is the normal being given
    //the same treatment.
    //ONE gust field, and everything the wind does reads off it (#276) — the grass leans by it below and the
    //shading darkens by it further down, so the bend and the band cannot disagree about where the wind is.
    //The speed handed over is the old plane wave's own PHASE speed, WindRippleSpeed / WindRippleFrequency,
    //so the gusts cross the field at exactly the rate the authored dials always meant; what changes is that
    //they are gusts instead of one straight edge 42 units wide.
    float gust = WindGust(worldPosition.xz, WindDirection, MeadowTime, WindRippleFrequency,
        WindRippleSpeed / max(WindRippleFrequency, 1e-4), footprint);

    //The cut's faces (#892): steep enough and the grass gives way to bare earth, under the water to silt and on the brook's
    //shore to gravel and earth; all keep a little of the relief, which reads as lumps of earth and not as blades
    float earth = cut * (1.0 - smoothstep(0.5, 0.78, baseNormal.y));
    float bare = max(max(earth, under), shore);

    //The reduced program (Low, and the far ring past the grid) gives the blades' relief up (#1028): on the reference APU it was
    //0.67 ms of Low's frame at the play camera and 0.96 by the brook, and the owner gave the grass's detail at Low up for it
    float relief = (detail ? GrassRelief(worldPosition.xz, footprint, gust) : 0.0) * (1.0 - flowerCover) * (1.0 - 0.8 * verge) * (1.0 - 0.6 * bare);
    float3 normal = PerturbNormalFromHeight(baseNormal, worldPosition, relief + flowerRelief);

    //Grass color, varied in broad patches so the field is not one flat green
    float patch = CloudNoise(worldPosition.xz * 0.15) * 0.5 + 0.5;
    float3 grass = lerp(GrassColorDark, GrassColor, patch);

    //Broader still, the DRY patches (#281): stretches of the field a few tens of metres across where the grass
    //has gone yellow-green. Squared, so most of the meadow stays lush and the dry ground comes in islands.
    float dry = saturate(CloudNoise(worldPosition.xz * 0.043 + 17.3) * 0.5 + 0.5);
    grass = lerp(grass, grass * float3(1.20, 1.03, 0.62), GrassDryPatchStrength * dry * dry);

    //CLUMPS (#281): grass grows in tufts, and a tuft is its own shade of green, in soft patches of a few tufts each
    //(clumpShade) inside broader ones of many (patchShade). Gradient noise used as it comes, never its zero set: a
    //noise's zero crossings are a web of thin winding lines, and darkened as "the seams between clumps" they read as
    //bark-beetle galleries - the owner (#944): "dark snaking curves, like the tracks of a bark beetle... we should
    //rather see a lawn". A lawn's ground detail is the blades' strokes below and the tips and hollows above; the
    //shade between tufts is the hollows' already. (The web was also a lattice of dark knots once, #674, until it
    //was the zero set of two noises; the patches here are smooth, with no knot.)
    //Band-limited as a whole: once a clump is a couple of pixels it would shimmer, so the lot fades to its mean and
    //the far field is simply green.
    //One of the reduced program's two cuts (see MeadowReducedPS).
    if (detail)
    {
        float clumpFade = saturate(1.0 - 2.5 * footprint / max(GrassClumpSize, 1e-3));
        float2 clumpDomain = worldPosition.xz / max(GrassClumpSize, 1e-3);
        float clumpShade = GradientNoise2(clumpDomain * 0.7 + 5.1);
        float patchShade = GradientNoise2(clumpDomain * 0.23 + 11.9);
        grass *= 1.0 + GrassClumpStrength * clumpFade * (0.32 * clumpShade + 0.22 * patchShade + 0.03);
        grass = lerp(grass, grass * float3(1.10, 1.0, 0.82), GrassClumpStrength * clumpFade * saturate(clumpShade));
    }

    //TIPS AND HOLLOWS (#281), off the very relief that tilts the normal: where the combed field stands high
    //the blades' light, drier tips are showing, where it dips the eye is looking down into the shade between
    //them. Normalised to the relief's own amplitude, so it means the same at any GrassReliefStrength; and it
    //needs no band limit of its own — the relief's octaves already fade with the footprint, so this fades
    //with them and the far field keeps its mean.
    float blade = relief / max(GrassReliefStrength * GRASS_FBM_GAIN, 1e-4);
    grass *= 1.0 + 0.32 * GrassTipStrength * clamp(blade, -1.0, 1.0);
    grass = lerp(grass, GrassTipColor, 0.45 * GrassTipStrength * saturate(blade));

    //BLADES SEEN FROM THE SIDE (#281). A standing blade is a vertical stroke to a camera looking across the
    //field, and nothing drawn on the ground plane is — every other term here is isotropic or combed along the
    //wind. A fine noise stretched along the ground direction TOWARDS THE CAMERA projects to exactly those
    //strokes: lines radiating from the vanishing point, upright in front of the lens. Light where a tip catches
    //the sky, dark in the gaps. Band-limited like everything at this scale, so it is the near field's and is gone
    //well before it could shimmer. Fixed to the ground and faded out as the view turns steep (#1190; GrassStrokes in
    //Grass.fxh says why the domain is never turned about a point far from the pixel).
    //The reduced program's other cut.
    if (detail)
    {
        grass *= 1.0 + 0.85 * GrassTipStrength * strokes;
        grass = lerp(grass, GrassTipColor, 0.5 * GrassTipStrength * saturate(strokes * 2.0));
    }

    //Wind combing the grass: the gust computed above, darkening the blades it lays over and letting the ones
    //behind it stand back up. Same dial and the same ±12 % it always had; what it is applied to is a patch
    //travelling downwind rather than an infinite plane wave (#276 — see WindGust in Noise.fxh).
    grass *= 1.0 + gust * WindRippleStrength;

    //The species' colours, a little varied flower to flower, its face and its eye (MeadowFlowerColor)
    float3 flowerColor = MeadowFlowerColor(flower, within, petalProfile, eyeDome, centreMask);

    //And a hint of the flower standing OVER the grass: a narrow contact shadow just outside the petals.
    //Inside the rosette it darkens grass the petals then replace, which leaves exactly the AA fringe of
    //the rim reading as the petal's own cast edge.
    float contact = present * resolvable * (1.0 - smoothstep(petalEdge, petalEdge * 1.45, radius));
    grass *= 1.0 - FLOWER_CONTACT_SHADOW * contact;

    //THE SMALL FLOWERS (#609's third round). Every reference meadow is thick with tiny ones - daisies and buttercups in
    //their hundreds, a few clover heads - under a scatter of big ones, and a grid of rosettes 2.2 units apart cannot be
    //that. So a finer grid of plain discs under them: at the size they are drawn a ring of petals is a pixel or two,
    //and a white disc with a yellow eye is what reads as a daisy. They follow the same drifts, mostly the patch's own
    //kind where it is a daisy or a buttercup patch, and they keep off the path and the banks as the rosettes do. Past
    //their resolution each drift keeps its colour as a tint instead of its flowers, which is what a flowering meadow
    //looks like from a hill - so where the discs fade out the field does not go plain green.
    //Only where they can be drawn, behind a branch on the footprint - a distance, so whole stretches of the frame
    //take one side - and past that only the tint below, which needs no cell of its own: measured at 0.125 ms on the
    //desktop's High with every pixel of the field walking the cell, and the far field is most of the pixels.
    float smallDensity = saturate(FlowerDensity * SMALL_FLOWER_DENSITY * (0.2 + 2.6 * driftField * driftField))
        * (1.0 - verge) * (1.0 - flowerless);
    float smallResolvable = saturate(1.5 - footprint / (SMALL_FLOWER_RADIUS * 2.5));

    [branch]
    if (smallResolvable > 0.0)
    {
        float2 smallCell = floor(worldPosition.xz / SMALL_FLOWER_SPACING);
        float2 smallWithin = frac(worldPosition.xz / SMALL_FLOWER_SPACING);
        //Two words of the cell's integer seed, salted apart from the big flowers' cells it shares coordinates with.
        //These repeated every 40 units on Hash21 (50 cells of 0.8), the plainest case of #674 in the game.
        HASH smallSeed = HashSalt(HashCell(smallCell), 7u);
        HASH smallSeed2 = HashSalt(smallSeed, 1u);
        //Their kind: the patch's where it is daisies or buttercups, three in four; otherwise daisy, buttercup or clover
        float smallKind = HashBits(smallSeed, 12u, 6u) < 0.75 && patchSpecies < 1.5 ? patchSpecies : floor(HashBits(smallSeed, 18u, 8u) * 2.99);
        float3 smallColor = smallKind < 0.5 ? float3(0.95, 0.95, 0.9) : (smallKind < 1.5 ? float3(0.98, 0.8, 0.1) : float3(0.78, 0.36, 0.62));
        float smallRadius = SMALL_FLOWER_RADIUS * (0.7 + 0.6 * HashBits(smallSeed, 26u, 6u)) / SMALL_FLOWER_SPACING;
        float2 smallCentre = smallRadius + float2(HashBits(smallSeed2, 0u, 8u), HashBits(smallSeed2, 8u, 8u)) * (1.0 - 2.0 * smallRadius);
        float smallDistance = length(smallWithin - smallCentre);
        //No derivative inside the branch: the footprint is the field's own, taken before any of them
        float smallAa = footprint / SMALL_FLOWER_SPACING + 1e-4;
        float smallMask = step(1.0 - smallDensity, HashBits(smallSeed, 0u, 12u)) * smallResolvable
            * (1.0 - smoothstep(smallRadius - smallAa, smallRadius + smallAa, smallDistance));
        //A daisy's yellow eye
        smallColor = lerp(smallColor, float3(0.98, 0.74, 0.12), (smallKind < 0.5 ? 1.0 : 0.0)
            * (1.0 - smoothstep(smallRadius * 0.35 - smallAa, smallRadius * 0.35 + smallAa, smallDistance)));
        grass = lerp(grass, smallColor, smallMask);
    }

    //And the drift's colour where they are too small to draw: their mean cover (a disc of the mean radius in its cell,
    //times how many cells carry one, a little over), in the patch's own colour rather than a cell's - a cell is under
    //a pixel by then, and its colour would be a speckle. A daisy drift pales the field, a buttercup one yellows it.
    float3 driftTint = patchSpecies < 0.5 ? float3(0.95, 0.95, 0.9) : (patchSpecies < 1.5 ? float3(0.98, 0.8, 0.1) : float3(0.9, 0.75, 0.8));
    float meanRadius = SMALL_FLOWER_RADIUS / SMALL_FLOWER_SPACING;
    grass = lerp(grass, driftTint, smallDensity * 3.14159 * meanRadius * meanRadius * (1.0 - smallResolvable) * 2.5);

    grass = lerp(grass, flowerColor, flowerMask);

    //THE CUT (#892), as the references draw it: the pond's step at the waterline and anything as steep bare earth in
    //layers, the brook's shore a low step of earth over a margin of gravel, the bed under the water silt, the earth dark
    //and wet just over the waterline. Behind a branch on the pixels any of it reaches - the swale's grassy bank and the
    //pond's take none of it - since the camera grid is never cut; nothing in it takes a derivative.
    [branch]
    if (cut > 0.0 && (earth > 0.0 || -carve.y < 0.45))
    {
        //The reduced program's banks are plain (#1028): no layers, clods or pebbles, 0.23 ms by the brook on the APU at Low
        float layers = detail ? sin(worldPosition.y * 11.0 + 2.0 * GradientNoise2(worldPosition.xz * 0.5)) * 0.5 + 0.5 : 0.5;
        float clods = detail ? GradientNoise2(worldPosition.xz * 3.1 + worldPosition.y * 2.3) : 0.0;
        float3 earthColor = lerp(CUT_EARTH_DARK, CUT_EARTH, saturate(0.65 * layers + 0.35 + 0.3 * clods));
        float3 siltColor = POND_SHALLOW_BED * (0.85 + 0.3 * clods);
        [branch]
        if (detail && carve.w > 0.0 && under > 0.0)
            siltColor = lerp(siltColor, BrookPebbles(worldPosition.xz, footprint, clods), carve.w);
        grass = lerp(grass, earthColor, max(earth, shore));
        //The margin's gravel, up to a ragged line under the step's foot: small pale pebbles packed in darker grit, their
        //grain faded to its mean where a pebble is under a pixel or two (the field's footprint, taken before any branch)
        float gravel = shore * (1.0 - smoothstep(0.1, 0.16, -carve.y + 0.05 * clods));
        float grain = saturate(2.0 - footprint * 40.0);
        float pebbles = detail ? max(GradientNoise2(worldPosition.xz * 14.0), 0.85 * GradientNoise2(worldPosition.xz * 23.0 + 5.3)) : 0.15;
        float3 gravelColor = lerp(GRAVEL_DARK, GRAVEL, lerp(0.6, 0.25 + 0.75 * smoothstep(0.0, 0.3, pebbles), grain));
        grass = lerp(grass, gravelColor * (0.85 + 0.3 * clods), gravel);
        grass = lerp(grass, siltColor, under);
        grass *= 1.0 - 0.45 * cut * (1.0 - smoothstep(0.0, 0.35, -carve.y));
    }

    //The path over everything the grass is: the verge pales and shortens, the middle is bare earth
    grass = lerp(grass, lerp(grass, PATH_VERGE, 0.55), verge * (1.0 - trodden));
    grass = lerp(grass, PATH_DIRT * dirt, trodden);

    //The shade the planting lays on the grass that the sun's map does not (#1340, ShadeMap): one tap, at the level the
    //pixel's footprint asks for (the footprint is taken above, before any branch: a tap that worked out its own level
    //inside one has no derivative to work it out from). Off the map the field is open.
    float2 planted = float2(1.0, 1.0);
    [branch]
    if (ShadeFrame.z > 0.0)
    {
        float2 shadeUv = (worldPosition.xz - ShadeFrame.xy) * ShadeFrame.z;
        float2 inside = step(abs(shadeUv - 0.5), 0.5);
        planted = lerp(planted, tex2Dlod(ShadeLinear, float4(shadeUv, 0.0, log2(max(footprint / ShadeFrame.w, 1.0)))).xy, inside.x * inside.y);
    }

    //Matte grass: the sun and the sky hemisphere, dimmed by the shared cloud shadow so the same clouds that
    //drift across the sky sweep their shadows over the field, by the crowns' own shadows and by a share of the pools
    float sunlight = CloudSunlight(worldPosition, SunDirection) * carve.z * planted.y * lerp(1.0, planted.x, SHADE_POOL_SUN);

    //The sun's cast shadows (#471), into the same sunlight factor the clouds dim, so everything read off it
    //is shadowed at once. What casts here: the island and the gun, and since #609 everything MeadowScatter plants -
    //the old trees, the hedges, the bales, the fences - and this is the scene the first chapter plays in, so it is
    //the shadow a new player sees first.
    [branch]
    if (ShadowStrength > 0.0)
        sunlight *= SunShadow(worldPosition, baseNormal, SunDirection);

    float ndotl = saturate(dot(normal, SunDirection));
    float3 skyAmbient = lerp(HorizonColor, ZenithColor, saturate(normal.y * 0.5 + 0.5));

    //Down in the cut less of the sky reaches (#892): the open bowl and the open swale alike
    float occlusion = (1.0 - saturate(carve.x / 1.6) * lerp(0.25, BROOK_OCCLUSION, carve.w)) * planted.x;
    float3 color = grass * (skyAmbient * AmbientStrength * occlusion + SunColor * ndotl * sunlight);

    //THE VELVET AND THE GLOW (#281), the two things no matte surface does and grass always does. Both off the
    //terrain's base normal rather than the perturbed one — they are about how the FIELD is seen, and the blade
    //relief is far too fine to decide it — and both kept off the flowers, which are petals and not blades.
    //
    // * The sheen: a meadow seen edge-on is a sea of blade tips catching the light, so it brightens and pales
    //   towards grazing — which is what makes a far slope read as a soft carpet and not a painted hill.
    // * The translucency: a blade is thin, and with the sun behind it light comes THROUGH, yellow-green. Looking
    //   towards the sun the field glows, strongest where it is seen edge-on and gone in the cloud shadows.
    float3 toCamera = normalize(CameraPosition - worldPosition);
    float grazing = 1.0 - saturate(dot(baseNormal, toCamera));
    grazing *= grazing * grazing;
    float bladeCover = (1.0 - flowerMask) * (1.0 - trodden) * (1.0 - bare);

    float3 sheenColor = lerp(grass, GrassTipColor, 0.5) + 0.12;
    color += bladeCover * GrassSheenStrength * grazing * sheenColor
        * (skyAmbient * AmbientStrength + SunColor * (0.35 * sunlight));

    float towardSun = saturate(dot(-toCamera, SunDirection));
    float backlit = towardSun * towardSun;
    backlit *= backlit * backlit;
    color += bladeCover * GrassTranslucency * backlit * sunlight * (0.35 + 0.65 * pow(grazing, 0.33))
        * SunColor * lerp(grass, GrassTipColor, 0.6);

    float dist = distance(CameraPosition, worldPosition);

    //THE SWARD (#1340): where the blades stand near the lens (Blades.fxh) what is seen between them is their own lower halves,
    //shaded by the others, and not open grass in the sun with its velvet: the blades were the darker and read as black stubble
    //on it in a shadow. As much as the blades hide the ground from where the lens looks: their silhouettes to a unit of ground
    //(one over the distance past the first ring's KeepAll) times how flat the view runs over it, so a view down from the play
    //camera, where the blades are a pixel or two, keeps the field's own grass. None where no blade stands (a bank steeper
    //than they keep to, the path, the bare ground, the shore), and none by where they end, so no circle marks it.
    [branch]
    if (BladeSward.x > 0.0)
    {
        float over = clamp(dot(baseNormal, toCamera), 0.05, 1.0);
        float hidden = 1.0 - exp(-SWARD_COVER * min(1.0, BladeSward.z / max(dist, 1e-3)) * sqrt(1.0 - over * over) / over);
        color *= 1.0 - BladeSward.x * hidden * bladeCover * (1.0 - 0.6 * verge) * smoothstep(0.68, 0.73, baseNormal.y)
            * (1.0 - smoothstep(0.25 * BladeSward.y, BladeSward.y, dist));
    }

    //Horizon haze: the distant hills soften into the skyline
    float haze = saturate(dist / HorizonHazeDistance);
    color = lerp(color, HorizonColor, haze * haze);

    return float4(FarFadeToSky(color, worldPosition), 1.0);
}
