//Mars.fx's height field (#1317): the crater octaves, the rocks and pebbles, the skyline's mesas, the big craters and
//MarsHeight over them. OffworldGround copies the height the vertex shader displaces by on the CPU (MarsGround, #1362: what
//a ball lands on; mirrorcheck scene=mars holds the two together), and TerrainMirror parts of it.

//One octave of craters: at most one per cell of a jittered lattice, and only the pixel's OWN cell is ever
//read - the single-cell trick Moon.fx's craters, the space starfield and the meadow's wildflowers all use.
//Derived from Moon.fx's (#125): this field is generic height-field math with nothing Moon-specific in it,
//so retexturing it rust rather than grey needed no change at the time. No longer identical - the Moon's later
//shadow terms (#508) never came here (#579), so the two have been separate copies since. See Moon.fx for the derivation
//of every constant below - CRATER_MIN_RADIUS/CRATER_MAX_RADIUS, the per-octave amplitudes and periods in
//MarsCraterField, and the margin arithmetic that keeps a crater inside its own cell (#240 there).
static const float CRATER_MIN_RADIUS = 0.12;
static const float CRATER_MAX_RADIUS = 0.21;

float MarsCraterLayer(float2 p, float seedOffset, float chance, out float ejecta)
{
    float2 cellId = floor(p);
    float2 f = p - cellId;

    ejecta = 0.0;

    float2 rollA = NoiseHash22(cellId + seedOffset) * 0.5 + 0.5;

    if (rollA.x > chance) return 0.0;

    float2 rollB = NoiseHash22(cellId + seedOffset + 47.9) * 0.5 + 0.5;
    float2 rollC = NoiseHash22(cellId + seedOffset + 91.7) * 0.5 + 0.5;

    float radius = lerp(CRATER_MIN_RADIUS, CRATER_MAX_RADIUS, rollB.x * rollB.x);
    float margin = radius * 1.6;
    float2 centre = margin + rollC * (1.0 - 2.0 * margin);

    float d = length(f - centre) / radius;

    if (d >= 1.6) return 0.0;

    float depth = lerp(0.55, 1.0, rollB.y);

    float cup = saturate(1.0 - d * d);
    float bowl = -cup * cup * depth;

    float rimWidth = lerp(0.18, 0.42, rollA.y);
    float rimT = (d - 1.0) / rimWidth;

    float rim = exp(-rimT * rimT) * smoothstep(1.6, 1.1, d);

    ejecta = rim * rollB.y;

    return bowl + rim * depth * 0.62;
}

#include "../Craters.fxh"
#include "../BankCover.fxh"
#include "../RoverTracks.fxh"

//How much darker the ground the rover's wheels turned over is (#745): the dust skin is thin, and every rover photograph
//shows its tracks as the darker ground under it
static const float TRACK_DARKEN = 0.25;

//HOW MANY CRATERS (#1167): the chance of a crater in a cell, per octave - Mars's own, not the Moon's. The Moon's figures
//(0.86, 0.82, 0.70 and the pixel octave's 0.64) are a highland's: every octave covers about the same share of the ground,
//so the four together laid bowls over 22 % of the plain and rims over 56 %, and the owner's "craters cover absolutely
//everything, Mars does not have so many". A Martian plain is a few big craters on open regolith, the small ones scattered.
//So the big octave keeps the Moon's chance (#638 asked for MORE big craters, and BigCraters stands on top of it) and the
//smaller three are thinned to about a fifth: the bowls cover 9.5 % of the plain, rims to 1.6 radii 24 %, and the three
//smaller octaves 3.2 % of it where they covered 15.8 (each octave's share is its chance x pi x MarsCraterLayer's mean squared
//radius, 0.0232 of a cell; MarsCraterCoverageTests measures it on the rolls themselves).
static const float CRATER_CHANCE_0 = 0.86;   //129-unit cells: a rim radius of 15-27 units, one crater in 140 x 140 units
static const float CRATER_CHANCE_1 = 0.20;   //49-unit cells: 6-10, one in 110 x 110
static const float CRATER_CHANCE_2 = 0.14;   //18.6-unit cells: 2.2-3.9, one in 50 x 50
static const float SMALL_CRATER_CHANCE = 0.10;   //the pixel octave's 7.2-unit cells (SmallCraterLayer): 0.9-1.5, one in 23 x 23
static const float SMALL_CRATER_PERIOD = 7.2;

float MarsCraterField(float2 p, out float ejecta)
{
    float e0, e1, e2;

    float height = MarsCraterLayer(TurnCrater(p, CRATER_TURN_0) * (1.0 / 129.0), 11.3, CRATER_CHANCE_0, e0) * 0.58
        + MarsCraterLayer(TurnCrater(p, CRATER_TURN_1) * (1.0 / 49.0), 37.7, CRATER_CHANCE_1, e1) * 0.29
        + MarsCraterLayer(TurnCrater(p, CRATER_TURN_2) * (1.0 / 18.6), 71.1, CRATER_CHANCE_2, e2) * 0.13;

    ejecta = max(e0 * 0.9, max(e1, e2 * 0.8));

    return height;
}

//The Moon's fourth, small-crater detail octave: the pixel's own (MarsGroundFields, MarsGroundBaked), normal-only - at this
//scale a crater is shading, not silhouette - and the one octave the clearing does not flatten: a small crater there is
//shaded as one, so its pale rim (MarsGroundFields' smallEjecta) stays with it
float SmallCraterLayer(float2 p, out float ejecta)
{
    return MarsCraterLayer(TurnCrater(p, CRATER_TURN_3) * (1.0 / SMALL_CRATER_PERIOD), 133.7, SMALL_CRATER_CHANCE, ejecta);
}

//The stone field: two lattices of boulders and pebbles, derived from Outback.fx's RockLayer (which has since
//grown its bornhardt shape and is no longer this copy's twin, #579) - a
//single-cell jittered lattice (the craters' own trick, above) shaped into a whaleback rock with a talus
//apron. Generic height-field math with nothing outback-specific in it: no gullies and no elongation to
//speak of here (ribDepth 0, a low maxElongation) because Mars rock is wind-worn, not water-cut, so the
//shape reads as a rounded stone rather than a ribbed bornhardt.
#define TALUS_REACH 1.3

#include "../Rocks.fxh"

float RockLayer(float2 p, float cellSize, float seed, float chance, float height,
    float minRadius, float maxRadius, float maxElongation, float ribDepth, out float shape, out float rib)
{
    shape = 0.0;
    rib = 0.0;

    float2 q = p / cellSize;
    float2 cellId = floor(q);
    float2 f = q - cellId;

    float2 rollA = NoiseHash22(cellId + seed) * 0.5 + 0.5;

    if (rollA.x > chance) return 0.0;

    float2 rollB = NoiseHash22(cellId + seed + 23.7) * 0.5 + 0.5;
    float2 rollC = NoiseHash22(cellId + seed + 57.1) * 0.5 + 0.5;
    float2 rollD = NoiseHash22(cellId + seed + 91.3) * 0.5 + 0.5;

    float radius = lerp(minRadius, maxRadius, rollB.x);
    float elongation = lerp(1.0, maxElongation, rollD.y);

    float margin = min(radius * TALUS_REACH * (1.0 + ribDepth) * elongation, 0.45);
    float2 centre = margin + rollC * (1.0 - 2.0 * margin);

    float2 centreWorld = (cellId + centre) * cellSize;
    float ramp = smoothstep(ClearingRadius, ClearingRadius + ClearingTransition, length(centreWorld));

    if (ramp <= 0.0) return 0.0;

    float2 local = RotateInto(f - centre, RollDirection(rollD));
    local.x /= elongation;

    float reach = length(local);
    float d1 = reach / radius;

    float2 radial = local * rsqrt(max(dot(local, local), 1e-6));
    rib = GradientNoise2(radial * 3.2 + cellId * 13.1 + seed);

    float ribbed = d1 * (1.0 + rib * ribDepth * smoothstep(0.20, 0.62, d1));

    float2 rollE = NoiseHash22(cellId + seed + 131.9) * 0.5 + 0.5;
    float lobeScale = lerp(0.40, 0.60, rollE.y);
    float2 lobeCentre = RollDirection(rollE) * radius * 0.5;

    float d2 = length(local - lobeCentre) / (radius * lobeScale);

    float crest = lerp(0.30, 0.55, rollA.y);
    float body = max(smoothstep(1.0, crest, ribbed), smoothstep(1.0, crest, d2) * lerp(0.55, 0.90, rollE.x));

    float apron = smoothstep(TALUS_REACH, 1.0, min(d1, d2));

    shape = saturate(body + apron * 0.45);

    return (body * 0.9 + apron * 0.1) * height * lerp(0.62, 1.0, rollB.y) * ramp;
}

//THE SKYLINE: layered mesas and buttes on a ring out in the dust. The plain used to run flat to a haze line,
//and a horizon with nothing standing on it is most of what read as bland - every rover photograph and every
//reference rendered for this has a crater wall or a range of flat-topped, sediment-banded hills across the
//distance. The shape is a low-frequency noise THRESHOLDED: a steep smoothstep turns its high ground into flat
//tops with cliffs around them, which is what a mesa is, and pulling a third of the profile towards quarter steps
//gives the flanks the ledges of eroding layers. The ring's own ramp feeds the threshold, so the mesas rise out of
//the plain as it recedes instead of starting at a circle. `mesa` comes back 0..1 - how far up the landform a
//point is - for the strata colouring.
float MesaField(float2 p, out float mesa)
{
    mesa = 0.0;

    float ring = smoothstep(MesaInnerRadius, MesaInnerRadius + 140.0, length(p));

    float shapeNoise = GradientNoise2(p * 0.0042) * 0.7 + GradientNoise2(p * 0.0115 + 3.7) * 0.3;
    float rise = shapeNoise + (ring - 1.0) * 0.5;

    float profile = smoothstep(MesaThreshold - 0.10, MesaThreshold + 0.03, rise);
    float ledges = floor(profile * 4.0 + 0.5) / 4.0;
    mesa = lerp(profile, ledges, 0.3);

    return MesaHeight * mesa;
}

//THE BIG CRATERS (#638, after the owner's verdict of 2026-09-29): "larger geometric craters are missing" - and
//his island ruling, that a crater is a HOLE and not a texture. The field above tops out at a bowl about 2.6 units
//deep under a rim some 20 units out, which from the play camera is a dark ellipse painted on the plain. Every
//reference (C:\Users\panrd\AI\sd\out\638-klein and 638-zimage: a rover's plain, from the air, the island among
//them) cuts deep bowls with raised rims into the ground, several near one another. So two sparse lattices of big
//ones: their periods share no small ratio and each lattice is turned its own way, so their cells never line up
//into rows, and one crater a cell at most - the single-cell trick again, a crater held inside its own cell by its
//reach. A crater's depth and its rim are shares of its OWN radius, as a real simple crater's are (a bowl about a
//fifth as deep as it is wide, rim to floor), so a big one is a big hole rather than a wide dimple. None stands
//whose blanket would reach the island's bank (BIG_CRATER_CLEARING): left out whole, never cut.
//OffworldGround.MarsBigCraters is the CPU copy - change the one and the other has to follow.
static const float BIG_CRATER_DEPTH = 0.3;       //the bowl's floor under the plain, as a share of the radius
static const float BIG_CRATER_RIM = 0.12;        //the rim's crest over it
static const float BIG_CRATER_BLANKET = 0.3;     //the ejecta blanket at the rim's foot, as a share of the rim
static const float BIG_CRATER_REACH = 1.9;       //how far out the blanket reaches, in radii
static const float BIG_CRATER_MIN = 0.07;        //the radius range, as a share of the cell
static const float BIG_CRATER_MAX = 0.13;
static const float2 BIG_CRATER_TURN_0 = float2(0.92050, 0.39073);   //23 degrees
static const float2 BIG_CRATER_TURN_1 = float2(0.39073, 0.92050);   //67 degrees
static const float2 BIG_CRATER_TURN_2 = float2(-0.37461, 0.92718);  //112 degrees
//How near the island a big crater's blanket may come, from the arena's centre: past the island's bank (#646), which
//stands on the plain's level, and well inside the crater field's own clearing - the references stand the island
//among craters, and the orbiting menu camera, the only one that shows Mars, sees little past a hundred units
static const float BIG_CRATER_CLEARING = 50.0;

//Everything one big crater does to a point, in ONE evaluation: its height over (or under) the plain, the height's
//gradient in world XZ - in closed form, the profile being radial, so the pixel's normal needs no taps of its own -
//the pale ejecta on its rim and blanket, and the light inside its bowl. THE LIGHT: from the ten units over the plain
//the menu's orbit and the play camera stand at, a bowl lit as brightly as the plain round it is a faint dent; what
//makes the references' craters read as HOLES from the ground is that they are dark inside - their walls hide part
//of the sky, and on the sun's side the rim hides the sun. The terrain casts nothing into the sun's map, so both are
//worked out here in closed form: the sky a point in a bowl still sees falls with how deep in it the point is, and the
//sun is hidden where the ray towards it, climbing at the sun's own slope, meets the rim's crest below the crest's
//height - one quadratic for the distance to the rim along the sun's bearing, the rim taken as a ring at its crest.
//⚠ Evaluated once a pixel, and not inside MarsHeight's three taps: at four evaluations of three lattices a pixel
//(three taps and the light) the craters cost 0.65 ms at High and 0.38 at Low on the desktop's front end.
struct BigCraterSample
{
    float Height;
    float2 Gradient;
    float Ejecta;
    float Occlusion;     //the share of the sky the bowl's walls hide
    float Sun;           //how much of the sun the rim leaves, 1 outside any bowl
};

void BigCraterLayer(float2 p, float period, float2 turn, float seed, float chance, float2 sunFlat, float sunSlope,
    inout BigCraterSample sample)
{
    float2 q = TurnCrater(p, turn) / period;
    float2 cellId = floor(q);
    float2 f = q - cellId;

    float2 rollA = NoiseHash22(cellId + seed) * 0.5 + 0.5;
    if (rollA.x > chance) return;

    float2 rollB = NoiseHash22(cellId + seed + 47.9) * 0.5 + 0.5;
    float2 rollC = NoiseHash22(cellId + seed + 91.7) * 0.5 + 0.5;

    float radius = lerp(BIG_CRATER_MIN, BIG_CRATER_MAX, rollB.x);
    float margin = radius * BIG_CRATER_REACH;
    float2 centre = margin + rollC * (1.0 - 2.0 * margin);

    //The turn is a rotation about the origin, so the centre's distance from the arena is the same in either frame
    float radiusWorld = radius * period;
    if (length((cellId + centre) * period) - radiusWorld * BIG_CRATER_REACH < BIG_CRATER_CLEARING) return;

    float2 v = f - centre;
    float d = length(v) / radius;
    if (d >= BIG_CRATER_REACH) return;

    //The bowl: round-floored and steep under the rim. Zero at the rim, so the rim and blanket sit on the plain's level
    float cup = saturate(1.0 - d * d);
    float bowl = -cup * (0.6 + 0.4 * cup);
    float bowlSlope = d < 1.0 ? 2.0 * d * (0.6 + 0.8 * cup) : 0.0;           //d(bowl)/dd

    //The rim's crest, a little sharper outside than in, and the blanket of thrown-out rock falling away from it,
    //both gone by BIG_CRATER_REACH (fall: 1 to 1.3 radii, easing to 0 at the reach)
    float width = d > 1.0 ? 0.28 : 0.2;
    float rimT = (d - 1.0) / width;
    float crest = exp(-rimT * rimT);
    float x = saturate((BIG_CRATER_REACH - d) / (BIG_CRATER_REACH - 1.3));
    float fall = x * x * (3.0 - 2.0 * x);
    float fallSlope = -6.0 * x * (1.0 - x) / (BIG_CRATER_REACH - 1.3);
    float spread = exp(-max(d - 1.0, 0.0) / 0.35);
    float spreadSlope = d > 1.0 ? -spread / 0.35 : 0.0;

    float rim = crest * fall;
    float blanket = BIG_CRATER_BLANKET * spread * fall;
    float rimSlope = -2.0 * rimT / width * crest * fall + crest * fallSlope;
    float blanketSlope = BIG_CRATER_BLANKET * (spreadSlope * fall + spread * fallSlope);

    sample.Height += (bowl * BIG_CRATER_DEPTH + (rim + blanket) * BIG_CRATER_RIM) * radiusWorld;

    //dh/dd, and d along the world: the unit vector from the centre, turned back out of the lattice's frame
    float slope = (bowlSlope * BIG_CRATER_DEPTH + (rimSlope + blanketSlope) * BIG_CRATER_RIM) * radiusWorld;
    float2 outward = TurnCrater(v * rsqrt(max(dot(v, v), 1e-10)), float2(turn.x, -turn.y));
    sample.Gradient += outward * (slope / radiusWorld);

    //Fresh excavated rock on the rim and the blanket: the pale ejecta the rust lightens towards
    sample.Ejecta = max(sample.Ejecta, saturate(rim + blanket * 1.5) * lerp(0.6, 1.0, rollA.y));

    [branch]
    if (d < 1.0)
    {
        //The sky: a point at the floor sees about half of it past the walls, one at the rim nearly all
        sample.Occlusion = max(sample.Occlusion, -0.55 * bowl);

        //The sun: the distance to the rim along the sun's bearing (in the lattice's frame), the ray's height there
        float2 sunTurned = TurnCrater(sunFlat, turn);
        float b = dot(v, sunTurned);
        float t = -b + sqrt(max(b * b - (dot(v, v) - radius * radius), 0.0));
        float pointHeight = (bowl * BIG_CRATER_DEPTH + (crest + BIG_CRATER_BLANKET) * BIG_CRATER_RIM) * radiusWorld;
        float crestHeight = (1.0 + BIG_CRATER_BLANKET) * BIG_CRATER_RIM * radiusWorld;
        float rayHeight = pointHeight + t * period * sunSlope;
        sample.Sun *= saturate((rayHeight - crestHeight) / (0.04 * radiusWorld) + 0.5);
    }
}

//Three lattices: incommensurate periods (their radii 14-26, 21-39 and 30-55 units), turned apart. The smallest is
//the one a low lens sees into: the menu's orbit and the play camera stand some ten units over the plain, and from
//there a crater shows its bowl only within about ten times that - so the near plain needs them densest.
BigCraterSample BigCraters(float2 p, float3 sun)
{
    BigCraterSample sample;
    sample.Height = 0.0;
    sample.Gradient = 0.0;
    sample.Ejecta = 0.0;
    sample.Occlusion = 0.0;
    sample.Sun = 1.0;

    float2 sunFlat = sun.xz * rsqrt(max(dot(sun.xz, sun.xz), 1e-6));
    float sunSlope = sun.y * rsqrt(max(dot(sun.xz, sun.xz), 1e-6));

    BigCraterLayer(p, 300.0, BIG_CRATER_TURN_0, 517.3, 0.62, sunFlat, sunSlope, sample);
    BigCraterLayer(p, 423.0, BIG_CRATER_TURN_1, 881.9, 0.55, sunFlat, sunSlope, sample);
    BigCraterLayer(p, 197.0, BIG_CRATER_TURN_2, 263.1, 0.6, sunFlat, sunSlope, sample);
    return sample;
}

//The full displaced height at a world point: flat at MarsLevelY inside the clearing around the island,
//rising into cratered ground with distance, with boulders and pebbles standing on it. UNLIKE THE MOON
//there is no highland belt and no planetary curvature - Mars keeps its air, so MarsTerrainPS's haze fade
//closes the horizon the ordinary way, not geometry. Tapped to displace the vertex (VS) and, thrice, for
//the per-pixel normal (PS). The mesas are NOT in it: the vertex adds them itself, and the pixel adds them only
//past the ring's inner radius (MarsTerrain), which is the whole saving of keeping them apart - measured, a mesa
//field summed in here and early-outing inside its own function cost the near plain as much as the far one. Nor are
//the big craters (#638): the vertex adds them, and the pixel evaluates them once with their gradient in closed form.
float MarsHeight(float2 p, out float ejecta, out float rockShape)
{
    float dist = length(p);
    float ramp = smoothstep(ClearingRadius, ClearingRadius + ClearingTransition, dist);

    float mare = MareBase(p);
    float field = MarsCraterField(p, ejecta) + mare * 0.18;

    //A crater the clearing flattens keeps no rim of fresh ejecta either (#1167): un-ramped, every crater of the field drew
    //its pale ring flat on the clearing's level, a crater painted on the ground rather than cut into it
    ejecta *= ramp;

    //Two lattices, ROTATED against each other (the outback's own reason) so the boulders and the pebbles
    //between them never come out ranked along one grid's rows. Neither carries a rib (ribDepth 0) - Mars
    //rock is wind-worn, not water-cut.
    float rockShapeA, pebbleShape, ribUnusedA, ribUnusedB;
    float rocks = RockLayer(p, RockSpacing, 311.7, RockChance, RockHeight,
        0.12, 0.22, 1.35, 0.0, rockShapeA, ribUnusedA);
    float pebbles = RockLayer(RotateInto(p, float2(0.8253, 0.5647)), PebbleSpacing, 733.1, PebbleChance, PebbleHeight,
        0.15, 0.28, 1.30, 0.0, pebbleShape, ribUnusedB);

    rockShape = saturate(rockShapeA + pebbleShape);

    return MarsLevelY + CraterAmplitude * ramp * field + rocks + pebbles;
}
