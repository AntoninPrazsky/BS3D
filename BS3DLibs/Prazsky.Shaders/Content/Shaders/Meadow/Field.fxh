//Meadow.fx's ground (#1317): the hills, the brook's and the path's courses, the brook's swale and the pond's crater
//cut into the field, the coarse grid's height, and the mouth where the brook meets the pond. MeadowCarve, MeadowPath,
//MeadowPatch and TerrainMirror compute it again on the CPU.

float BrookLateral(float2 p)
{
    float d = length(p);
    float wander = BrookMeander * (0.6 * sin(d * 0.017 + 2.4) + 0.4 * sin(d * 0.049 + 0.3));
    //The bearing off the brook's own centreline at this distance, taken in that line's frame rather than as atan2 of p
    //less the bearing and the wander: the same angle, but within a few hundredths of zero wherever the brook is, where the
    //compiler's atan2 agrees with MeadowPath's. Taken the old way it was up to two thousandths of a unit of lateral off,
    //which the groove's walls (#892) steepen into a hundredth of height - mirrorcheck's tolerance - 280 out.
    float centre = BrookBearing + wander / d;
    float2 along = float2(cos(centre), sin(centre));
    float angle = atan2(along.x * p.y - along.y * p.x, dot(along, p));
    float off = step(d, ClearingRadius * BROOK_START) + step(1.5707963, abs(angle));
    return d * angle + off * 1e4;
}

float PathLateral(float2 p)
{
    float d = length(p);
    float angle = atan2(p.y, p.x) - PathBearing;
    angle -= 6.2831853 * round(angle / 6.2831853);
    float wander = PathMeander * (0.7 * sin(d * 0.021 + 0.6) + 0.3 * sin(d * 0.057 + 2.1));
    //Off its length the answer is far enough away to be no path at all
    float off = step(d, ClearingRadius * PATH_START) + step(1.5707963, abs(angle));
    return d * angle - wander + off * 1e4;
}

//Gentle rolling hills: smooth sines (not the mountains' ridges), low around the arena centre (world
//origin) and rising into hills with distance, so the meadow is flat where the arena stands and rolls up
//towards the horizon. Sampled three times per vertex for the finite-difference normal. The FIELD, before the brook and
//the pond are cut into it (#892): what the camera grid displaces by - TerrainMirror.MeadowGround, term for term.
float GroundHeight(float2 p)
{
    float dist = length(p);
    float ramp = smoothstep(ClearingRadius, ClearingRadius + ClearingTransition, dist);

    float rolling = 0.5 * sin(dot(p, float2(0.020, 0.015)))
        + 0.3 * sin(dot(p, float2(-0.013, 0.024)) + 1.5)
        + 0.2 * sin(dot(p, float2(0.031, 0.026)) + 3.0);

    float basin = ClearingRelief * sin(dot(p, float2(0.05, 0.035)));

    float natural = MeadowLevelY + basin + HillHeight * ramp * (rolling * 0.5 + 0.5);

    //The terrace the pond lies on and the brook runs down (#1405): MeadowTerrace.Raised, term for term. The higher of the
    //hill and the terrace, rounded, easing away to the meadow either side of its middle line and round its inner end
    float2 q = p - PondCentre;
    float along = dot(q, TerraceAxis);
    float on = clamp(along, 0.0, TERRACE_LENGTH);
    float past = max(along - TERRACE_RISE_FROM, 0.0);
    float terrace = PondLevel + TERRACE_SLOPE * past * past / (past + TERRACE_EASE)
        - TERRACE_BRIM * smoothstep(0.0, TERRACE_BRIM_RUN, -along);
    float whole = 1.0 - smoothstep(TERRACE_HALF, TERRACE_HALF + TERRACE_FALL + TERRACE_FALL_OUT * on / TERRACE_LENGTH,
        length(q - TerraceAxis * on));
    float lacks = terrace - natural;
    float rounding = max(TERRACE_ROUND - abs(lacks), 0.0) / TERRACE_ROUND;
    natural += whole * (max(lacks, 0.0) + rounding * rounding * TERRACE_ROUND * 0.25);

    //And the knoll rises under the old tree (#609's third round)
    float2 k = p - KnollCentre;
    float knoll = saturate(1.0 - dot(k, k) / (KnollRadius * KnollRadius));
    return natural + KnollHeight * knoll * knoll;
}

//The camera grid's normal: forward differences two units across, as its vertex shader takes it
float3 GroundNormal(float2 xz, float h)
{
    float e = 2.0;
    float hx = GroundHeight(xz + float2(e, 0.0));
    float hz = GroundHeight(xz + float2(0.0, e));
    return normalize(float3(-(hx - h) / e, 1.0, -(hz - h) / e));
}

//--- THE BROOK'S SWALE AND THE POND'S CRATER (#892) ------------------------------------------------------------------
//The owner: the brook and the pond "have no real geometric depth - the brook should be a groove cut into the ground and
//the pond a kind of irregular crater - only inside them is then the water surface"; and of the first groove's earth walls,
//"as if an excavator dug a hole there; a natural brook looks a little different". MeadowCarve.cs is the CPU copy, term
//for term, and its notes say how the swale and the crater are made; change the one and the other has to follow, then run
//mirrorcheck on the meadow. The camera grid cannot carry the cut (5.5 units a cell against a bank two or three units
//wide): it draws GroundHeight with a hole here, and the patch MeadowPatch.cs builds draws the cut.
static const float BROOK_DROP = 1.25;                     //MeadowCarve.BROOK_DROP: the water under the field
static const float BROOK_CARVE_BED = 0.55;                //MeadowCarve.BROOK_BED: the bed under the water
static const float BROOK_SHALLOWS = 0.8;                  //MeadowCarve.BROOK_SHALLOWS: how far in from the edge it shelves up
static const float BROOK_MARGIN_RISE = 0.1;               //MeadowCarve.BROOK_MARGIN_RISE, _MIN, _MAX: the gravel margin
static const float BROOK_MARGIN_MIN = 0.1;
static const float BROOK_MARGIN_MAX = 0.9;
static const float BROOK_STEP = 0.22;                     //MeadowCarve.BROOK_STEP, BROOK_STEP_RUN: the earth step at its back
static const float BROOK_STEP_RUN = 0.3;
static const float BROOK_BANK_WIDTH = 2.4;                //MeadowCarve.BROOK_BANK, _PER_RISE, _MAX: the grassy bank
static const float BROOK_BANK_PER_RISE = 2.0;
static const float BROOK_BANK_MAX = 4.4;
static const float BROOK_LEVEE = 0.12;                    //MeadowCarve.BROOK_LEVEE: the lip at its top
static const float CARVE_TAIL = 3.0;                      //MeadowCarve.CARVE_TAIL
static const float BROOK_REFERENCE = 2.4;                 //MeadowCarve.BROOK_REFERENCE
static const float BROOK_CARVE_FADE = 150.0;              //MeadowCarve.BROOK_CARVE_FADE, _END: its spring
static const float BROOK_CARVE_END = 170.0;
static const float BROOK_HOLE_END = 172.0;                //MeadowCarve.BROOK_HOLE_END
static const float BROOK_CARVE_HALF = 7.9;                //MeadowCarve.BROOK_CARVE_HALF, BROOK_HOLE_HALF
static const float BROOK_HOLE_HALF = 9.3;
static const float POND_DROP = 1.25;                      //MeadowCarve.POND_DROP
static const float POND_SHELF_DEPTH = 0.35;               //MeadowCarve.POND_SHELF_DEPTH (POND_SHELF is the shelf's width)
static const float POND_DEEP = 1.0;                       //MeadowCarve.POND_DEEP, POND_DEEP_OVER
static const float POND_DEEP_OVER = 6.0;
static const float POND_STEP = 0.35;                      //MeadowCarve.POND_STEP, POND_RISE, POND_BANK, POND_LIP
static const float POND_RISE = 0.6;
static const float POND_BANK_WIDTH = 3.0;
static const float POND_LIP = 0.35;
static const float POND_CARVE_RADIUS = 19.0;              //MeadowCarve.POND_CARVE_RADIUS, POND_HOLE_RADIUS
static const float POND_HOLE_RADIUS = 21.5;
static const float CARVE_ROUND = 0.35;                    //MeadowCarve.CARVE_ROUND: the lip's rounding, world units of height
static const float CARVE_NONE = 1e4;

//The camera grid's cell (TerrainPass sets it) and where its vertices fall in the world, in cells: the grid moves by whole
//cells, so its vertices are always on one lattice and the patch can ease onto the very triangles it draws
float GridCell;
float CoarseGridPhase;

//MeadowPath.BrookPoint: the point side units across the brook's line, d from the arena
float2 BrookPointAt(float d, float side)
{
    float wander = BrookMeander * (0.6 * sin(d * 0.017 + 2.4) + 0.4 * sin(d * 0.049 + 0.3));
    float angle = BrookBearing + (wander + side) / d;
    return float2(cos(angle), sin(angle)) * d;
}

float BrookPresence(float d)
{
    return 1.0 - smoothstep(BROOK_CARVE_FADE, BROOK_CARVE_END, d);
}

//MeadowCarve.BrookWaterHalf: the water's half-width, wavering, and narrowing to a trickle at its spring (#979)
float BrookWaterHalf(float d)
{
    return BrookWidth * 0.5 * (1.0 + 0.12 * sin(d * 0.23 + 0.4) + 0.07 * sin(d * 0.61 + 2.0)
        + 0.05 * sin(d * 1.9 + 0.7) + 0.03 * sin(d * 3.7 + 2.9)) * (0.4 + 0.6 * BrookPresence(d));
}

float BrookReference(float d)
{
    float centre = GroundHeight(BrookPointAt(d, 0.0));
    return min(centre, min(GroundHeight(BrookPointAt(d, -BROOK_REFERENCE)), GroundHeight(BrookPointAt(d, BROOK_REFERENCE))));
}

//MeadowCarve.BrookMargin, BrookBank, BrookLevee: the gravel margin's width, the grassy bank's on level ground and the lip's
//height at distance d on side `side` (-1 or 1) of the centreline, each on its own slow wobble
float BrookMargin(float d, float side)
{
    return BROOK_MARGIN_MIN + (BROOK_MARGIN_MAX - BROOK_MARGIN_MIN)
        * smoothstep(-0.6, 0.6, side * (0.6 * sin(d * 0.071 + 0.8) + 0.4 * sin(d * 0.19 + 2.1)));
}

float BrookBank(float d, float side)
{
    return BROOK_BANK_WIDTH * (1.0 + 0.16 * sin(d * 0.053 + 1.7 + 1.3 * side) + 0.08 * sin(d * 0.137 + 0.4 + 2.2 * side));
}

float BrookLevee(float d, float side)
{
    return BROOK_LEVEE * smoothstep(-0.2, 0.8, 0.6 * sin(d * 0.087 + 0.3 + 1.9 * side) + 0.4 * sin(d * 0.23 + 1.2 + 0.7 * side));
}

//MeadowCarve.BrookBed: the bed and the margin s past the water's edge, over the water's own level
float BrookBed(float s, float margin)
{
    return -BROOK_CARVE_BED * (1.0 - smoothstep(-BROOK_SHALLOWS, 0.0, s))
        + BROOK_MARGIN_RISE * smoothstep(-0.05, 0.15, s)
        + BROOK_STEP * smoothstep(margin, margin + BROOK_STEP_RUN, s);
}

//MeadowPath.PondOutline: the shore as a multiple of the mean radius
float PondOutline(float a)
{
    return 1.0 + 0.16 * sin(2.0 * a + 0.7) + 0.09 * sin(3.0 * a + 2.3) + 0.05 * sin(5.0 * a + 4.1);
}

float PondBankWidth(float a)
{
    return POND_BANK_WIDTH * (1.0 + 0.35 * sin(4.0 * a + 0.9) + 0.25 * sin(7.0 * a + 2.6));
}

float PondCrater(float e, float bank)
{
    return -POND_SHELF_DEPTH * (1.0 - smoothstep(-POND_SHELF, 0.0, e))
        - POND_DEEP * (1.0 - smoothstep(-POND_SHELF - POND_DEEP_OVER, -POND_SHELF, e))
        + POND_STEP * smoothstep(-0.1, 0.35, e)
        + (POND_DROP + POND_RISE - POND_STEP) * smoothstep(0.2, bank, e)
        + CARVE_TAIL * max(e - bank, 0.0);
}

float PondLip(float e, float bank, float a)
{
    float height = POND_LIP * (0.6 + 0.4 * sin(3.0 * a + 1.7) + 0.25 * sin(5.0 * a + 0.2));
    float crest = 0.2 + 0.6 * (bank - 0.2) + 0.4;
    return height * (1.0 - smoothstep(0.0, 1.3, abs(e - crest)));
}

//MeadowCarve.CarveMin: the lower of two heights, rounded over CARVE_ROUND (a polynomial smooth minimum), so the cut's lip
//is a curve the grass rolls over and not a crease, which the patch's triangles drew as a zigzag along the wall's top
float CarveMin(float a, float b)
{
    float h = max(CARVE_ROUND - abs(a - b), 0.0) / CARVE_ROUND;
    return min(a, b) - h * h * CARVE_ROUND * 0.25;
}

//MeadowCarve.BrookSwale: the bed and the margin blended into the field's own height across the bank, so the bank meets the
//field with no crease on any hill, widening where it has further to climb; and the lip at its top
float BrookSwale(float field, float lateral, float d, float water)
{
    float side = lateral < 0.0 ? -1.0 : 1.0;
    float s = abs(lateral) - BrookWaterHalf(d);
    float margin = BrookMargin(d, side);
    float bed = CarveMin(field, water + BrookBed(s, margin));
    float foot = margin + BROOK_STEP_RUN;
    float bank = min(max(BrookBank(d, side), (field - water - BROOK_MARGIN_RISE - BROOK_STEP) * BROOK_BANK_PER_RISE), BROOK_BANK_MAX);
    float up = smoothstep(foot, foot + bank, s);
    float lip = smoothstep(0.35, 0.8, up) * (1.0 - smoothstep(0.85, 1.0, up));
    return bed + (field - bed) * up + BrookLevee(d, side) * lip;
}

//MeadowCarve.Height: the field with the cut in it. Beside it, the field the cut is made in (the pond's lip on it), the
//water standing over this point (far below where there is none) and whether the cut here is the brook's.
float CarvedHeight(float2 p, out float field, out float water, out float brook)
{
    float height = GroundHeight(p);
    float crater = CARVE_NONE;
    water = -CARVE_NONE;
    brook = 0.0;

    float2 q = p - PondCentre;
    float r2 = dot(q, q);
    [branch]
    if (r2 < POND_CARVE_RADIUS * POND_CARVE_RADIUS)
    {
        float a = atan2(q.y, q.x);
        float e = sqrt(r2) - PondRadius * PondOutline(a);
        float bank = PondBankWidth(a);
        height += PondLip(e, bank, a);
        crater = PondLevel - POND_DROP + PondCrater(e, bank);
        water = PondLevel - POND_DROP;
    }
    field = height;

    float lateral = BrookLateral(p);
    [branch]
    if (abs(lateral) < BROOK_CARVE_HALF)
    {
        float d = length(p);
        float presence = BrookPresence(d);
        float reference = BrookReference(d);
        float cut = presence * (height - BrookSwale(height, lateral, d, reference - BROOK_DROP));
        height -= cut;
        if (cut > 0.0 && height < crater)
        {
            water = reference - BROOK_DROP * presence;
            brook = 1.0;
        }
    }

    return CarveMin(height, crater);
}

//The meadow's ground: TerrainMirror.Meadow, term for term, and what mirrorcheck holds it to
float TerrainHeight(float2 p)
{
    float field, water, brook;
    return CarvedHeight(p, field, water, brook);
}

//What the camera grid draws at p: its own triangle's plane through three of its vertices (TerrainMirror.OnGrid's split)
float CoarseGridHeight(float2 p)
{
    float2 g = p / GridCell - CoarseGridPhase;
    float2 cell = floor(g);
    float2 f = g - cell;
    float2 corner = (cell + CoarseGridPhase) * GridCell;
    float hb = GroundHeight(corner + float2(GridCell, 0.0));
    float hc = GroundHeight(corner + float2(0.0, GridCell));
    if (f.x + f.y <= 1.0)
    {
        float ha = GroundHeight(corner);
        return ha + f.x * (hb - ha) + f.y * (hc - ha);
    }
    float hd = GroundHeight(corner + GridCell);
    return hd + (1.0 - f.x) * (hc - hd) + (1.0 - f.y) * (hb - hd);
}

//How much of the patch is the cut and how much the camera grid: 1 wherever the cut can reach, easing to 0 at the edge of
//the grid's hole, past which the patch lies on the grid's own triangles. MeadowCarve.PatchWeight is the CPU's copy, which
//the trees' roots are laid by (#1416): keep the two in one change
float PatchWeight(float2 p)
{
    float pond = 1.0 - smoothstep(POND_CARVE_RADIUS, POND_HOLE_RADIUS, distance(p, PondCentre));
    float brook = (1.0 - smoothstep(BROOK_CARVE_HALF, BROOK_HOLE_HALF, abs(BrookLateral(p))))
        * (1.0 - smoothstep(BROOK_CARVE_END, BROOK_HOLE_END, length(p)));
    return max(pond, brook);
}

//How much sun reaches a point down in the brook's swale at height y: a low sun across the swale is stood in the way of by
//the top of the bank on its own side, so the far bank is lit, and the lower part of the near one and the water under it are
//in its shade. The cross section only: along a straight swale the sun's run along it changes nothing. The top is where the
//bank meets the field on level ground (its widening on a hill left out: the shade is soft, and this is per vertex).
float GrooveSun(float2 p, float y)
{
    float d = length(p);
    float2 across = float2(-p.y, p.x) / d;                //the way BrookLateral grows here
    float sunAcross = dot(SunDirection.xz, across);
    float towards = sunAcross >= 0.0 ? 1.0 : -1.0;
    float top = BrookWaterHalf(d) + BrookMargin(d, towards) + BROOK_STEP_RUN + BrookBank(d, towards);
    float run = towards * top - BrookLateral(p);
    float lip = GroundHeight(BrookPointAt(d, towards * top));
    float rise = run * SunDirection.y / max(abs(sunAcross), 1e-3);
    return lerp(1.0, smoothstep(-0.12, 0.12, y + rise - lip), BrookPresence(d) * step(0.0, run));
}

//THE MOUTH (#970): the brook runs into the pond as one water. The owner saw "a sharp straight line in the water separating
//the brook from the pond ... here it must connect smoothly": the pond's water took its depth off the crater alone where the
//brook's channel runs on under it, so its cover fell from nearly whole to the Fresnel's at the shore, and its ripples and its
//sun stepped there too. The two water meshes still meet at the shore, each clipping the other's side, but nothing the water
//is shaded by depends on which drew a pixel: the depth is the deeper of the brook's bed and the crater wherever both are, the
//brook's current slackens over its last MOUTH_UP units and carries MOUTH_INTO units into the pond in a tongue that fans out
//(MOUTH_SPREAD a unit in) and dies away into the pond's calm, and the swale's shade on the water and its banks lifts before
//the shore, where the swale's bank opens into the crater's. MeadowCarve.WaterShading is the CPU copy, and
//MeadowCarveTests.TheWaterIsOneSurfaceThroughTheMouth holds it continuous round the mouth.
float BrookMouth;                                         //MeadowCarve.BrookMouth: the distance from the arena at which the brook's centreline crosses the shore
static const float MOUTH_UP = 3.0;                        //MeadowCarve.MOUTH_UP, _INTO, _SPREAD, _SOFT
static const float MOUTH_INTO = 7.0;
static const float MOUTH_SPREAD = 0.5;
static const float MOUTH_SOFT = 2.0;
static const float MOUTH_CURRENT_HALF = 2.5;              //MeadowCarve.MOUTH_CURRENT_HALF: the brook's water mesh's half-width

//MeadowPath.PondShore: how far p stands outside the pond's shore, negative on the water, and its bearing round the centre
float PondShore(float2 p, out float a)
{
    float2 q = p - PondCentre;
    a = atan2(q.y, q.x);
    return length(q) - PondRadius * PondOutline(a);
}

//MeadowCarve.MouthCurrent: how much of the brook's current there is d from the arena, lateral off its line
float MouthCurrent(float d, float lateral)
{
    float fan = MOUTH_CURRENT_HALF + MOUTH_SPREAD * max(BrookMouth - d, 0.0);
    return smoothstep(BrookMouth - MOUTH_INTO, BrookMouth + MOUTH_UP, d) * (1.0 - smoothstep(fan, fan + MOUTH_SOFT, abs(lateral)));
}

//GrooveSun as the mouth leaves it: all of the swale's shade from MOUTH_UP outside the pond's shore out (bit for bit), none at
//the shore (MeadowCarve.GrooveShadeShare)
float MouthGrooveSun(float groove, float shore)
{
    return groove + (1.0 - groove) * (1.0 - smoothstep(0.0, MOUTH_UP, shore));
}
