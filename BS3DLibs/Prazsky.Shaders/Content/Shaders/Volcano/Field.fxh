//Volcano.fx's height field (#1317): the cone's massing, the rivers' courses, the ridges and the dormant rise, the
//country past the field, and TerrainHeight over them. VolcanoCountry and VolcanoLava compute it again on the CPU.

//--- Height field ------------------------------------------------------------------------------------------

//The cone's analytic massing at a world XZ, relative to VolcanoLevelY and BEFORE the clearing ramp: the
//flank, the crater bitten out of its summit and the gullies raked down it. Mirrored term for term by
//TerrainMirror.Volcano, which places the vents and the rivers' lights on this surface - the one
//term that mirror leaves out is the scoria fBm below, whose few units are invisible under a lamp.
float VolcanoMassing(float2 p)
{
    float2 d = p - ConeCenterXZ;
    float r = length(d);
    float bearing = atan2(d.y, d.x);

    //Shallow at the foot, steepest across the middle of the flank, rounding off at the summit - the profile
    //of a young stratovolcano rather than the straight-sided cone pow(t, 1) would give.
    //
    //THE RADIUS FED IN HERE IS CLAMPED TO CraterRadius, not r itself - #223's own shipped bug, found by
    //looking at the summit rather than by the maths. Evaluated at r the cone's flank is maximal exactly at
    //r = 0 for any ConeProfile > 0 (its slope there is -ConeProfile / ConeRadius, never zero), so
    //subtracting a crater term that is ALSO maximal at r = 0 only steepens the final approach to a point -
    //it cannot put the true summit anywhere but dead centre, whatever CraterDepth is. The clamp is what
    //moves the peak: the flank now plateaus at its own r = CraterRadius height for every r inside it, so
    //that plateau - not a receding point - is the surface the crater below is cut into.
    float flankRadius = max(r, CraterRadius);
    float t = saturate(1.0 - flankRadius / ConeRadius);
    float flank = ConeHeight * pow(t, ConeProfile);

    //The bowl cut into that plateau: zero at the rim (r = CraterRadius, where it must join the ordinary
    //flank with no step - and does, since the clamp above holds the plateau at exactly the unclamped
    //flank's own value there) and CraterDepth deep at the vent. The rim itself is not drawn taller than the
    //plateau it sits on; it reads as a rim only because the bowl falls away on one side of it and the
    //ordinary flank falls away on the other - a real crater's whole shape, not an added lip.
    float crater = CraterDepth * smoothstep(CraterRadius, 0.0, r);

    //Radial gullies, absent at the crater rim and at the foot, deepest across the flank the lava runs down.
    //The inner sine bends them so they are not a clean starburst.
    //
    //SceneRenderer.SnapToGully solves this same term for its floors and lays the rivers in them, so the
    //flows run where the ground drains. Change the expression and change that one with it.
    float rake = 0.5 - 0.5 * cos(bearing * GullyCount + 2.0 * sin(bearing * 3.0));
    float gullyBand = smoothstep(CraterRadius * 1.3, ConeRadius * 0.30, r)
        * smoothstep(ConeRadius * 1.15, ConeRadius * 0.85, r);

    return flank - crater - GullyDepth * rake * gullyBand;
}

//--- The country's height (#748) --------------------------------------------------------------------------

//The flow's margin over the field's level: a levee standing proud of the field behind it, then the front's face
//falling FrontHeight to the land. A flow ends in a WALL, not a colour line - every reference draws the black lava
//stopping at a raised, ragged edge with the land lower beyond it.
float FrontProfile(float outside)
{
    float levee = LEVEE_HEIGHT * smoothstep(-LEVEE_RUN, -FRONT_LIP, outside);
    float fall = smoothstep(-FRONT_LIP, FRONT_FOOT, outside);
    return levee * (1.0 - fall) - FrontHeight * fall;
}

//The river at p: the signed distance across its meandering centre line, how far along the course the nearest point
//is, and the water's level there over VolcanoLevelY; and the course's direction there and how fast its water falls
//along it, which LandAt carries the three on by. A loop over a uniform count with no gradient operation, run once a
//vertex (the pixels read its answers interpolated) and in the height probe.
float3 RiverCourse(float2 p, out float2 direction, out float levelRate)
{
    float best = 1e12;
    float side = 1.0;
    float along = 0.0;
    float level = 0.0;
    float2 run = float2(1.0, 0.0);
    float fall = 0.0;

    ARRAY_LOOP(i, RiverPoints - 1, MAX_RIVER_POINTS - 1)
    {
        float4 a = RiverPath[i];
        float4 b = RiverPath[i + 1];
        float2 e = b.xy - a.xy;
        float2 w = p - a.xy;
        float t = saturate(dot(w, e) / dot(e, e));
        float2 q = w - e * t;
        float d2 = dot(q, q);
        if (d2 < best)
        {
            best = d2;
            side = e.x * w.y - e.y * w.x < 0.0 ? -1.0 : 1.0;
            along = lerp(a.z, b.z, t);
            level = lerp(a.w, b.w, t);
            run = e;
            fall = b.w - a.w;
        }
    }

    float runLength = length(run);
    direction = run / runLength;
    levelRate = fall / runLength;

    //The meanders: two sines of the distance along the course, so the river swings across its valley and the
    //valley follows it (a meander is the river's, not the ground's)
    float meander = MEANDER_A1 * sin(along * MEANDER_K1 + MEANDER_P1) + MEANDER_A2 * sin(along * MEANDER_K2 + MEANDER_P2);
    return float3(side * sqrt(best) - meander, along, level);
}

//The ranges from their three noises: rounded crests along the zero contours of a broad one, over a finer one, and knolls
//and saddles along them from a third (a range's skyline is never one smooth curve). Rounded, not the sharp 1 - |n| of a
//ridged noise: the ranges stand 700 units out and more, on the far ring's cells of about a degree, and a sharp crest
//drawn by them was a polyline of straight runs against the sky - the low-poly look, not a mountain.
float Ridge(float3 n)
{
    float crest = saturate(1.0 - 2.6 * n.x * n.x);
    return 0.75 * crest * crest + 0.25 * saturate(1.0 - 2.6 * n.y * n.y) + RIDGE_W3 * n.z;
}

//The dormant cone on the horizon: an old volcano, worn round. Its flank plateaus at DORMANT_SUMMIT of its radius for
//the main cone's reason (VolcanoMassing), with a shallow hollow worn into the plateau where its crater was.
float DormantRise(float2 p)
{
    float r = length(p - DormantCone.xy);
    float t = saturate(1.0 - max(r, DormantCone.z * DORMANT_SUMMIT) / DormantCone.z);
    return DormantCone.w * (pow(t, DORMANT_PROFILE) - DORMANT_HOLLOW * smoothstep(DormantCone.z * DORMANT_SUMMIT, 0.0, r));
}

//The land's figures at a point (#748), what its height is composed from: how far past the field's edge, the river, and
//the noises the hills and the ranges are made of. LandAt works them out with their slopes, and the vertex program
//carries them two units on (Carried) to the neighbours its normal is differenced against instead of working them out
//three times: the river's course is a loop over 27 points and the edge, hills and ranges eight noises, and evaluated at
//all three points they made the vertex program three times its old length. The height at the vertex itself - the one
//the mirror copies - takes them exact.
struct Land
{
    float ConeR;      //distance from the cone's axis (exact at a neighbour too: it is cheap)
    float Outside;    //how far past the field's edge
    float3 River;     //RiverCourse's: across, along, the water's level
    float Hills;      //the hills' two octaves
    float3 Ridge;     //the ranges' three noises
};

struct LandSlopes
{
    float2 Outside;
    float2 Across;
    float2 Along;
    float2 Level;
    float2 Hills;
    float2 Ridge1;
    float2 Ridge2;
    float2 Ridge3;
};

//How far short of the field's edge the land's own figures are worked out: the neighbours stand two units off, and the
//distance past the edge moves under two units for each (its slope is the bearing's plus the edge's, under 1.83)
static const float LAND_FIGURES_FROM = -6.0;

//The field's edge is three octaves of the clouds' noise read on the world (a bearing would tear along atan2's seam):
//tongues where one flow ran further than the next, lobes on them and the margin's ragged run. One octave drew a wavy
//circle, the rim of a plate seen from the cone's far side. Their slopes summed stay under one, so the distance past it
//is a true distance to within that. CloudNoiseD's values are CloudNoise's (the same corners and fade), with the slope.
Land LandAt(float2 p, out LandSlopes slopes)
{
    Land land;
    float2 fromCone = p - ConeCenterXZ;
    land.ConeR = length(fromCone);

    float3 e1 = CloudNoiseD(p * EDGE_F1 + EDGE_O1);
    float3 e2 = CloudNoiseD(p * EDGE_F2 + EDGE_O2);
    float3 e3 = CloudNoiseD(p * EDGE_F3 + EDGE_O3);
    land.Outside = land.ConeR - (FieldReach + FieldLobes * (EDGE_W1 * e1.x + EDGE_W2 * e2.x + EDGE_W3 * e3.x));
    slopes.Outside = fromCone / max(land.ConeR, 1e-3)
        - FieldLobes * (EDGE_W1 * EDGE_F1 * e1.yz + EDGE_W2 * EDGE_F2 * e2.yz + EDGE_W3 * EDGE_F3 * e3.yz);

    land.River = float3(1e4, 0.0, 0.0);
    land.Hills = 0.0;
    land.Ridge = 0.0;
    slopes.Across = 0.0;
    slopes.Along = 0.0;
    slopes.Level = 0.0;
    slopes.Hills = 0.0;
    slopes.Ridge1 = 0.0;
    slopes.Ridge2 = 0.0;
    slopes.Ridge3 = 0.0;

    [branch]
    if (land.Outside > LAND_FIGURES_FROM)
    {
        float2 direction;
        float levelRate;
        land.River = RiverCourse(p, direction, levelRate);
        float meanderRate = MEANDER_A1 * MEANDER_K1 * cos(land.River.y * MEANDER_K1 + MEANDER_P1)
            + MEANDER_A2 * MEANDER_K2 * cos(land.River.y * MEANDER_K2 + MEANDER_P2);
        slopes.Across = float2(-direction.y, direction.x) - meanderRate * direction;
        slopes.Along = direction;
        slopes.Level = levelRate * direction;

        float3 h1 = CloudNoiseD(p * HILL_F1 + HILL_O1);
        float3 h2 = CloudNoiseD(p * HILL_F2 + HILL_O2);
        land.Hills = h1.x + 0.5 * h2.x;
        slopes.Hills = HILL_F1 * h1.yz + 0.5 * HILL_F2 * h2.yz;

        float3 r1 = CloudNoiseD(p * RIDGE_F1 + RIDGE_O1);
        float3 r2 = CloudNoiseD(p * RIDGE_F2 + RIDGE_O2);
        float3 r3 = CloudNoiseD(p * RIDGE_F3 + RIDGE_O3);
        land.Ridge = float3(r1.x, r2.x, r3.x);
        slopes.Ridge1 = RIDGE_F1 * r1.yz;
        slopes.Ridge2 = RIDGE_F2 * r2.yz;
        slopes.Ridge3 = RIDGE_F3 * r3.yz;
    }

    return land;
}

//The land's figures carried `offset` on from where they were worked out, to first order (offset is two units; the
//noises' shortest wavelength is 55 and the river's bends are rounded), at the point p they are carried to
Land Carried(Land land, LandSlopes slopes, float2 offset, float2 p)
{
    Land carried;
    carried.ConeR = length(p - ConeCenterXZ);
    carried.Outside = land.Outside + dot(slopes.Outside, offset);
    carried.River = land.River + float3(dot(slopes.Across, offset), dot(slopes.Along, offset), dot(slopes.Level, offset));
    carried.Hills = land.Hills + dot(slopes.Hills, offset);
    carried.Ridge = land.Ridge + float3(dot(slopes.Ridge1, offset), dot(slopes.Ridge2, offset), dot(slopes.Ridge3, offset));
    return carried;
}

//The land past the front, added to `relative` (the massing and the front over the field's level), and the river's
//valley cut into it. Only past the field's edge (the caller's branch); `land` brings it in over the front's foot.
//
//The land RISES from the front's foot towards the horizon (LandRise), rolls (the hills) and stands up into ranges past
//them, with the dormant cone among them; that rise is also what keeps it in view from a camera at the arena, which
//looks across the field's raised edge. The hills and ridges ease down to nothing in the valley (`shoulder`), so the
//valley floor is the rise alone, and the water lies RIVER_SINK under that (its levels are VolcanoCountry's): the cut
//is a min() against the bank's profile, so it carves where the land stands higher and leaves lower ground alone, and
//the channel itself is laid exactly level across, which is what the water is drawn on.
float CountryHeight(float2 p, Land figures, float relative)
{
    float3 river = figures.River;
    float outside = figures.Outside;
    float d = abs(river.x);
    float land = smoothstep(0.0, LAND_RAMP, outside);

    float rise = LandRise * smoothstep(0.0, LAND_RISE_RUN, figures.ConeR - FieldReach);
    float hills = HillHeight * smoothstep(HILLS_FROM, HILLS_TO, outside) * figures.Hills;
    float ridgeShare = smoothstep(RIDGES_FROM, RIDGES_TO, outside);
    float ridges = RidgeHeight * ridgeShare * Ridge(figures.Ridge);
    float valleyHalf = VALLEY_HALF + VALLEY_WIDENING * ridgeShare;
    float shoulder = smoothstep(RiverHalfWidth + BANK_RUN, valleyHalf, d);
    float ground = rise + (hills + ridges) * shoulder;
    ground = max(ground, rise + DormantRise(p));

    relative += land * ground;

    float bank = river.z + GRAVEL_RISE * smoothstep(RiverHalfWidth, RiverHalfWidth + BANK_RUN, d)
        + FLOOD_SLOPE * max(d - RiverHalfWidth - BANK_RUN, 0.0);
    relative = lerp(relative, min(relative, bank), land * smoothstep(valleyHalf, valleyHalf * 0.5, d));
    relative = lerp(relative, river.z, land * (1.0 - smoothstep(RiverHalfWidth - 0.5, RiverHalfWidth + 0.5, d)));
    return relative;
}

//The terrain displacement at a world XZ from the land's figures there: flat at the island's foot, rising into the flank
//with distance from the ARENA (not from the cone), so the play surface sits in a clearing exactly as it does in every
//other terrain scene.
float HeightOf(float2 p, Land figures, uniform int scoriaOctaves)
{
    float ramp = smoothstep(ClearingRadius, ClearingRadius + ClearingTransition, length(p));

    //Broken scoria over the whole field. Mean zero, so it does not lift the clearing as the ramp opens - the
    //failure Desert.fx's trailing constant exists to prevent. Past the front a quarter of it is left: ground is
    //never a table, and what is left is under the land's own grain.
    float scoria = ScoriaRelief * Fbm2(p * 0.038, scoriaOctaves)
        * lerp(0.25, 1.0, 1.0 - smoothstep(-FRONT_LIP, FRONT_FOOT, figures.Outside));

    float relative = VolcanoMassing(p) + scoria + FrontProfile(figures.Outside);

    [branch]
    if (figures.Outside > 0.0)
        relative = CountryHeight(p, figures, relative);

    return VolcanoLevelY + ramp * relative;
}

//The height at p with its land worked out there, exact: what the vertex program displaces each vertex by and what the
//height probe reads. `country` hands back what the pixels need of the land (#748): how far past the field's edge p
//stands, and the river's across and along there.
float TerrainHeightAt(float2 p, uniform int scoriaOctaves, out float3 country)
{
    LandSlopes slopes;
    Land figures = LandAt(p, slopes);
    country = float3(figures.Outside, figures.River.x, figures.River.y);
    return HeightOf(p, figures, scoriaOctaves);
}

float TerrainHeight(float2 p, uniform int scoriaOctaves)
{
    float3 country;
    return TerrainHeightAt(p, scoriaOctaves, country);
}
