//Volcano.fx's ground as it is lit (#1317): the lava's radiance and its rivulets, the field's crust, the woods and the
//country past them, the fade to the sky, and Shaded over them.

//--- Pixel -------------------------------------------------------------------------------------------------

//The flow's own surface at one point, as radiance: the chilled crust rafts it carries, the open core down its
//middle, the streamlines in that core and the fissures in the channel's bed, which stay put while the rafts
//roll over them and glow where a lead between rafts uncovers them (#554). `detail` is the caller's crackle fade -
//the lines and cracks are hairlines, and past the distance they resolve they are replaced by their own mean.
float3 FlowRadiance(RiverSample river, float footprint, float detail)
{
    //0 on the centre line, 1 at the bank; 0 just below the vent, 1 at the front
    float acrossN = saturate(abs(river.Across) / max(river.HalfWidth, 1e-3));
    float run = saturate((river.ConeR - CraterRadius) / max(river.Reach - CraterRadius, 1.0));

    //The open core: wide under the vent, a thread by the front, and torn wider in slow patches along the
    //way - where the crust has broken up and the melt is showing through.
    float tear = GradientNoise2(float2(river.Along * 0.03, 3.7));
    float coreWidth = lerp(CORE_AT_VENT, CORE_AT_FRONT, run) * (0.75 + 0.5 * tear);
    float core = 1.0 - smoothstep(coreWidth * 0.5, coreWidth, acrossN);

    //The streamlines in the core: bright threads and duller ones lying downstream, side by side. STRIPES
    //whose phase a stretched noise bends, not the zero contour of that noise: a contour closes on itself
    //round every saddle, and the first cut drew the core full of long glowing eyes where the references draw
    //parallel striations. SIGNED across, or the pattern is mirrored about the centre line. Sharpened by the
    //cube, so the bright threads are narrow and the dull ones wide - and faded to the cube's own mean,
    //5/16, as the stripes approach the pixel.
    float bend = GradientNoise2(float2(river.Across * 0.2, river.Along / (STREAM_STRETCH * 1.5)));
    float stripe = 0.5 + 0.5 * cos(river.Across * STREAM_FREQUENCY + 2.5 * bend);
    float stream = lerp(0.3125, stripe * stripe * stripe, saturate(1.5 - footprint * STREAM_FREQUENCY * 0.5));

    //TWO LAYERS, AND THEY MOVE DIFFERENTLY (#554). The glowing fissures are the channel's BED: a network of
    //seams in the ground the flow runs in, and they stay where they are. The crust is a skin of rafts CARRIED
    //on the melt, and it rolls downstream over them. Until #554 both were one Voronoi web read in the scrolled
    //coordinate, so the whole cracked pattern slid down the flank with the melt - which the owner read the
    //right way round: the seams are fixed and the lava flows through and over them.
    //
    //The fissures: the old anisotropic web, read in the channel's UNSCROLLED coordinate (the distance from
    //the cone's axis itself, not Along). Still long along the flow - the seams run the way the channel
    //does, and an isotropic Voronoi here is the honeycomb the first build drew. Warped for the reason every
    //Voronoi in this file is: a jittered lattice still has a lattice in it.
    float2 bedUV = float2(river.Across / (PlateSize * 0.9), river.ConeR / (PlateSize * 3.2));
    float bedEdge = VoronoiEdge2(bedUV + float2(GradientNoise2(bedUV * 0.35),
                                                GradientNoise2(bedUV * 0.35 + 11.3)) * 0.6);
    float fissure = 1.0 - saturate(bedEdge * 11.0);

    //The rafts: a noise in the SCROLLED coordinate, stretched along the flow, thresholded into crust that
    //covers the bed and open leads between rafts where it does not. RAFT_COVER of the channel is crust; a
    //fissure under a raft is only a trace (RAFT_SHOW) and one in a lead glows in full, so the seams are
    //uncovered and buried again as the rafts pass - which is the whole reading of lava rolling over them.
    float2 raftUV = float2(river.Across / (PlateSize * 1.4), river.Along / (PlateSize * 5.0));
    float lead = 1.0 - smoothstep(RAFT_COVER - 0.12, RAFT_COVER + 0.12, GradientNoise2(raftUV) * 0.5 + 0.5);
    float crack = fissure * lerp(RAFT_SHOW, 1.0, lead);

    //Past the distance the cracks resolve, their own mean: about a tenth of the crust.
    crack = lerp(0.1, crack, detail);
    lead = lerp(0.3, lead, detail);

    //The melt pulses slowly as the supply behind it surges, and cools on its way down.
    float surge = 0.85 + 0.15 * sin(VolcanoTime * 0.7 + river.Along * 0.05);
    float heat = saturate((0.55 + 0.45 * stream) * (1.0 - 0.35 * run) * surge);
    float3 melt = lerp(LavaCool, LavaHot, heat * heat) * (0.55 + 0.45 * heat);

    //What the crust itself radiates: a dull red where it is young and thin, near the vent; its cracks glow
    //through it at a cooler colour than the core does.
    //An open lead between rafts is the melt itself showing, a moving dull glow the rafts carry down with
    //them - kept far under the core's, or the channel turns back into the lit width #509 took away.
    float3 crust = LavaCool * (CrustGlow + LEAD_GLOW * lead) * (1.0 - 0.7 * run)
        + lerp(LavaCool, LavaHot, 0.3) * crack * CrackGlow * (1.0 - 0.5 * run);

    //And the bank: where the crust tears from the levee the melt shows as a thin bright line along the
    //flow's edge, which is what outlines every lobe in the references.
    float bank = smoothstep(0.62, 0.84, acrossN) * (1.0 - smoothstep(0.84, 1.0, acrossN));
    crust += LavaCool * bank * 0.6 * lerp(1.0, 0.5, detail);

    return lerp(crust, melt, core);
}

//The rivulets: thin incandescent threads running down the cone from its crater, a few of them long and most
//short, each wandering as it goes. Every eruption the references drew had them - a cone streaked with fine
//glowing lines, not banded by five wide ones.
//
//Sampled on a CIRCLE in noise space, (cos b, sin b) scaled, and not on the bearing itself: atan2's bearing
//jumps by 2π across -X, and a noise read off it tears along that line from the crater to the foot (the
//cavern's mineral veins shipped with exactly that scar once). The circle is a closed curve in the noise's
//domain, so it comes back round to itself with no seam; the outback's gullies are drawn the same way.
float Rivulets(float2 around, float coneR, float footprint)
{
    float n = GradientNoise3(float3(around * RIVULET_ANGULAR, coneR * RIVULET_RADIAL));
    float thread = GlowLine(n, RIVULET_WIDTH, footprint * RIVULET_ANGULAR / max(coneR, 1.0));

    //Which threads run, and how far each gets: a coarse field round the cone that does not change down it,
    //so a thread is on or off for its whole length and stops at its own reach.
    float gate = GradientNoise3(float3(around * RIVULET_ANGULAR * 0.35, 5.3));
    float active = smoothstep(-0.05, 0.25, gate);
    float reach = ConeRadius * (0.32 + 0.4 * saturate(gate * 1.2 + 0.5));

    float start = smoothstep(CraterRadius * 0.9, CraterRadius * 1.25, coneR);
    float stop = 1.0 - smoothstep(reach * 0.6, reach, coneR);

    return thread * active * start * stop;
}

//The field's own surface at one pixel (#223, #509, #554), as radiance before the haze: the rock, the heat off the
//flows and the hairlines, the flows themselves, the crater's lake and the sheen. Its own function since #748, so a
//pixel of the land past the field pays for none of it (VolcanoSurface's branches). `normal` and `relief` come in,
//because the derivatives behind them cannot be taken in the branch this runs in; `rubble` is the flow front's face
//(#748), broken clinker in blocks that takes no sheen and glows in a few cracks. Everything else it works out from the
//interpolants itself rather than taking it in, so nothing of the field's is held live across the land's branch.
float3 FieldSurface(VolcanoVertexOutput input, float footprint, float3 normal, float relief, float sunlight, float rubble,
    uniform bool fullDetail)
{
    float3 worldPosition = input.WorldPosition;
    float3 view = normalize(CameraPosition - worldPosition);
    float2 fromCone = worldPosition.xz - ConeCenterXZ;
    float coneR = length(fromCone);
    float2 around = fromCone / max(coneR, 1e-3);

    //How much per-pixel detail this pixel can still resolve. Everything cellular fades out against it well
    //before its cells reach pixel size - a Voronoi web left running to the horizon is a field of crawling
    //sparks, and this one is EMISSIVE, so it would spark straight through the glare pass.
    float detail = saturate(1.0 - footprint * 0.09);
    float crackleFade = saturate(1.0 - footprint * 0.55);

    RiverSample river = SampleRivers(worldPosition.xz, footprint, fullDetail);

    //--- The rock ----------------------------------------------------------------------------------------
    //Black basalt with patches of weathered grey scoria, and the ground round the summit OXIDISED: every
    //flank the references drew is dark grey below and a dark rust-red towards the crater, where the hot
    //gases have been at it. Keyed to the same broad field so it comes in patches and not as a ring.
    float rockPatch = saturate(Fbm2BandLimited(worldPosition.xz * 0.03, fullDetail ? 3 : 2, footprint * 0.03) * 1.6 + 0.5);
    float3 albedo = lerp(RockColor, RockColorLight, rockPatch * detail);

    float oxide = (1.0 - smoothstep(CraterRadius * 1.1, ConeRadius * 0.6, coneR)) * saturate(rockPatch * 1.5 + 0.2);
    albedo = lerp(albedo, ScoriaColor, oxide);


    //--- Lighting ----------------------------------------------------------------------------------------
    float ndotl = saturate(dot(normal, SunDirection));
    float3 skyAmbient = lerp(HorizonColor, ZenithColor, saturate(normal.y * 0.5 + 0.5));
    float3 light = skyAmbient * AmbientStrength + SunColor * ndotl * sunlight;

    float3 color = albedo * light;

    //Heat off the flows: the band beside a flow glows with what the flow is throwing on it. An ADDED
    //radiance rather than a tint on the albedo - lit black rock is still black rock, and at 2 % albedo a
    //multiplied light would not show at all.
    //Kept faint: at 0.3 the halos of the five flows met under the summit and washed the whole upper cone
    //orange, where every reference keeps the rock between the flows black.
    color += LavaCool * river.Halo * river.Halo * 0.07;

    //--- The rivulets and the cracks in the field --------------------------------------------------------
    //Both are hairlines of light on the dark ground, and both are in the full program only: they are the
    //reduced program's pair (see the techniques). Both sit behind DATA branches with no gradient operation
    //inside - the footprint was taken above.
    if (fullDetail)
    {
        [branch]
        if (coneR < ConeRadius * 0.75)
        {
            float rivulet = Rivulets(around, coneR, footprint) * (1.0 - river.Halo);
            float hotter = 1.0 - saturate(coneR / (ConeRadius * 0.75));
            color += lerp(LavaCool, LavaHot, 0.25 + 0.45 * hotter) * rivulet * RivuletStrength;
        }

        //Sinuous cracks in the crust of the field, a few patches of them and more beside the flows, where the
        //ground is still hot underneath: the zero contour of a noise, which draws a WANDERING line where a
        //Voronoi web would draw a net. Which patches crack is decided first and cheaply, and the line itself
        //only where one does - see FieldCracks for why that needs a noise that knows its own slope.
        //And along a stretch of the front here and there (#748): the margin is where the crust is thinnest.
        float cracked = max(smoothstep(0.25, 0.5, GradientNoise2(worldPosition.xz * 0.006 + 17.3)), river.Halo * 0.6);
        [branch]
        if (rubble > 0.0)
            cracked = max(cracked, rubble * smoothstep(0.15, 0.4, GradientNoise2(worldPosition.xz * 0.012 + 8.8)));
        cracked *= 1.0 - river.Mask;

        [branch]
        if (cracked > 0.0)
            color += lerp(LavaCool, LavaHot, 0.2) * FieldCracks(worldPosition.xz, footprint) * cracked * FieldCrackStrength;
    }

    //--- The flow ----------------------------------------------------------------------------------------
    //Behind a data branch: a flow is a narrow band of any frame, and its crust costs a Voronoi and three
    //noise taps that every pixel beside it paid until #509.
    float gloss = (1.0 - rockPatch) * (1.0 - oxide) * (1.0 - rubble);

    [branch]
    if (river.Mask > 0.0)
    {
        float3 flow = CrustColor * light + FlowRadiance(river, footprint, crackleFade);

        //The flow is opaque and replaces what is under it rather than adding to it - lava is rock.
        color = lerp(color, flow, river.Mask);
        gloss = lerp(gloss, 1.0, river.Mask);
    }

    //--- The crater's lake -------------------------------------------------------------------------------
    //Every crater the references drew at night holds molten lava: plates of dark crust drifting outward over
    //it from where it wells up, their seams incandescent. The one place in the scene a Voronoi web is the
    //right picture - a lake's crust is plates, where a flow's is streaks. Its walls are lit by it.
    [branch]
    if (coneR < CraterRadius * 1.25)
    {
        float walls = 1.0 - smoothstep(CraterRadius * 0.6, CraterRadius * 1.25, coneR);
        color += LavaCool * walls * 0.12;

        float lake = 1.0 - smoothstep(CraterRadius * 0.4, CraterRadius * 0.62, coneR);
        float2 lakeUV = (fromCone - around * VolcanoTime * 0.6) / (PlateSize * 2.5);
        float lakeEdge = VoronoiEdge2(lakeUV + float2(GradientNoise2(lakeUV * 0.4),
                                                      GradientNoise2(lakeUV * 0.4 + 9.1)) * 0.6);
        float seam = lerp(0.15, 1.0 - saturate(lakeEdge * 5.0), crackleFade);
        float upwell = 1.0 - smoothstep(0.0, CraterRadius * 0.22, coneR);
        float heat = saturate(max(seam * CrackGlow * 3.0, upwell));
        float3 lava = CrustColor * light + LavaCool * CrustGlow + lerp(LavaCool, LavaHot, heat * heat) * heat;

        color = lerp(color, lava, lake);
        gloss *= 1.0 - lake;
    }

    //--- The sheen ---------------------------------------------------------------------------------------
    //Cooled lava is glass. Black pahoehoe and a flow's chilled skin reflect the sky as a slate sheen, which is
    //the only thing that separates a lava field from a heap of soot at night - every ground-level reference
    //draws it. Fresnel-weighted, so it is the grazing ground the play camera looks across that takes it, and
    //the scoria and the oxidised summit do not (they are rough).
    float3 reflected = reflect(-view, normal);
    float fresnel = 0.04 + 0.96 * pow(1.0 - saturate(dot(normal, view)), 5.0);
    //Mostly the ZENITH, even at grazing: this dome's horizon uniform is a warm lit band far brighter than
    //the storm deck the scene actually stands under, and reflected in full it turned the whole field into
    //brown mud. A little of it is kept, so the sheen still follows the dome.
    float3 skyReflection = lerp(ZenithColor, HorizonColor, 0.08 * (1.0 - saturate(reflected.y)));

    //On the CRESTS of the ropy relief and not as a film: the references' pahoehoe catches the sky along each
    //fold and is black in between, and an even sheen reads as a wet floor.
    float crests = saturate(0.35 + relief * 2.5);
    color += skyReflection * fresnel * gloss * crests * SheenStrength;

    //The front's face (#748): aa clinker, blocks of it lighter and darker - a flow's margin is rubble that has tumbled
    //off its top, not the glassy skin of the field behind it. A shade on the finished colour and the last thing done,
    //where little else is live: laid into the albedo at the top, with the rock's patches and the rivers still live, it
    //cost the compiled program four temporaries.
    [branch]
    if (rubble > 0.0)
        color *= lerp(1.0, 0.55 + 1.6 * saturate(0.5 + 1.4 * GradientNoise2(worldPosition.xz * 0.7 + 3.3)), rubble);

    return color;
}

//How wooded the land is at p, 0 to 1 (#748): a two-octave field thresholded into belts, kept off the front, the
//river's banks and the village's fields. VolcanoCountry.ForestCover is the same mask, and the planting stands its
//spruces where it is high; here it darkens the ground under them to a forest floor - and past where anything is
//planted, to the dark a wooded hill is from far away.
float ForestCover(float2 p, float outside, float d, float villageD)
{
    float n = CloudNoise(p * FOREST_F1 + FOREST_O1) + 0.5 * CloudNoise(p * FOREST_F2 + FOREST_O2);
    return smoothstep(FOREST_LOW, FOREST_HIGH, n)
        * smoothstep(FOREST_FROM, FOREST_FROM + FOREST_RUN, outside)
        * smoothstep(RiverHalfWidth + FOREST_RIVER_FROM, RiverHalfWidth + FOREST_RIVER_TO, d)
        * smoothstep(FIELDS_REACH * 0.7, FIELDS_REACH * 1.05, villageD);
}

//The land past the field (#748), as radiance before the haze: the scorched band the flow burned on its way, pasture,
//the woods' floor, the village's patchwork of plots and the lane along the river, heath and scree on the ranges, the
//dormant cone bare above its woods, the river's gravel bars and the water. `country` is the vertex shader's (how far
//past the edge, the river's across and along). Everything here is a field of the world position or a noise that hands
//back its own slope (CloudNoiseD): this runs in a data branch, where no derivative may be taken. It works out its own
//normal and view from the interpolants, as FieldSurface does, for the same reason.
float3 CountrySurface(VolcanoVertexOutput input, float footprint, float sunlight)
{
    float3 worldPosition = input.WorldPosition;
    float2 p = worldPosition.xz;
    float outside = input.Country.x;
    float across = input.Country.y;
    float along = input.Country.z;
    float d = abs(across);
    float rise = worldPosition.y - (VolcanoLevelY - FrontHeight);

    //The ground's own grain: tussocks, ruts and clods tilting the light near, an even field far; and the folds a hillside
    //is made of - spurs and the gullies between them, too fine for the grid that draws the land - which still read across
    //a valley, where the grain is long gone. Both tilt the normal by the noise's own slope. The light is worked out
    //straight away, so the normal and the slopes are done with before the materials are laid (register pressure: see
    //VolcanoSurface): lit as the field is, the dome's hemisphere and the sun through the clouds and the shadow map.
    float3 baseNormal = normalize(input.WorldNormal);
    float steep = 1.0 - smoothstep(0.62, 0.82, baseNormal.y);
    float3 grain = CloudNoiseD(p * 0.23 + 4.7);
    float3 folds = CloudNoiseD(p * 0.03 + 8.3);
    float near = saturate(1.0 - footprint * 0.45);
    float3 normal = normalize(baseNormal - float3(grain.y, 0.0, grain.z) * (0.23 * 0.6 * near)
        - float3(folds.y, 0.0, folds.z) * (0.03 * 7.0 * saturate(1.5 - footprint * 0.04)));
    float3 light = lerp(HorizonColor, ZenithColor, saturate(normal.y * 0.5 + 0.5)) * AmbientStrength
        + SunColor * (saturate(dot(normal, SunDirection)) * sunlight);
    float tussock = grain.x * near;

    //The pasture: green, and dried to straw in patches
    float patch = CloudNoise(p * 0.017 + 6.1) + 0.5 * CloudNoise(p * 0.061 + 1.7);
    float3 albedo = lerp(PastureColor, PastureDry, saturate(0.5 + 1.2 * patch)) * (1.0 + 0.2 * tussock);

    //The village's fields: a patchwork of plots laid along one axis, the hedges between them. No surveyor drew these:
    //the boundaries wander, every row of plots is shifted along on its own, and no plot grows evenly.
    float villageD = length(p - VillageXZ);
    [branch]
    if (villageD < FIELDS_REACH)
    {
        float2 rel = p - VillageXZ;
        float2 q = float2(dot(rel, PLOT_AXIS), dot(rel, float2(-PLOT_AXIS.y, PLOT_AXIS.x)))
            + float2(CloudNoise(p * 0.011 + 2.2), CloudNoise(p * 0.011 + 9.9)) * 10.0;
        float row = floor(q.y / PLOT_DEPTH);
        float2 cellF = float2(q.x / PLOT_LENGTH + Hash21(float2(row, 3.7)), q.y / PLOT_DEPTH);
        float2 cell = floor(cellF);
        float2 f = frac(cellF);
        float2 edge = min(f, 1.0 - f) * float2(PLOT_LENGTH, PLOT_DEPTH);
        //A hedge is a metre wide: past the distance it resolves it widens to the pixel and dims in proportion
        float hedgeWidth = 0.8 + footprint * 0.5;
        float hedge = (1.0 - smoothstep(hedgeWidth, hedgeWidth + 0.8 + footprint, min(edge.x, edge.y))) * (0.9 / (0.9 + footprint * 0.25));

        float kind = Hash21(cell + 17.0);
        float3 plot = kind < 0.28 ? CropColor : kind < 0.48 ? SoilColor : kind < 0.7 ? StubbleColor : kind < 0.86 ? PastureColor * 1.12 : PastureDry;
        float furrows = (kind < 0.48 ? 0.5 : 0.0) * sin(q.y * 4.2) * saturate(1.0 - footprint * 1.6);
        plot *= (1.0 + 0.3 * furrows) * (0.82 + 0.36 * saturate(0.5 + CloudNoise(p * 0.05 + cell * 3.1)));

        float fields = (1.0 - smoothstep(FIELDS_REACH * 0.55, FIELDS_REACH, villageD + 45.0 * patch))
            * smoothstep(VILLAGE_CORE, VILLAGE_CORE + 25.0, villageD)
            * smoothstep(RiverHalfWidth + 14.0, RiverHalfWidth + 30.0, d)
            * smoothstep(FOREST_FROM, FOREST_FROM + 40.0, outside);
        albedo = lerp(albedo, lerp(plot, HedgeColor, hedge), fields);
    }

    //The woods' floor, and the dark of a wooded hill past the planting
    float forest = ForestCover(p, outside, d, villageD);
    albedo = lerp(albedo, ForestFloorColor * (0.8 + 0.4 * saturate(0.5 + patch)), forest);

    //The high ground: heath on the ranges with the woods thinning into it, scree where they are steep, and the dormant
    //cone bare above its own woods
    float high = smoothstep(55.0, 95.0, rise + 18.0 * patch);
    albedo = lerp(albedo, HeathColor * (1.0 + 0.3 * patch), high * (1.0 - 0.6 * forest));
    albedo = lerp(albedo, ScreeColor, steep * high);
    float bare = 1.0 - smoothstep(DormantCone.z * 0.36, DormantCone.z * 0.6, length(p - DormantCone.xy) + 40.0 * patch);
    albedo = lerp(albedo, ScorchedColor * 1.8, bare);

    //The scorched band before the front: what the flow burned on its way, char with ash lying on it in drifts, its far
    //line broken into the grass rather than ruled round the field
    float scorch = 1.0 - smoothstep(SCORCH_FROM, SCORCH_TO, outside + 26.0 * CloudNoise(p * 0.013 + 3.3) + 9.0 * patch);
    float ash = smoothstep(-0.1, 0.35, CloudNoise(p * 0.045 + 8.2));
    albedo = lerp(albedo, lerp(ScorchedColor, AshColor, 0.6 * ash), scorch);

    //The lane along the river to the village, on its bank, a fixed way off the river's course (not off its meanders:
    //a lane runs straight where the water swings)
    [branch]
    if (abs(along - VillageRiver.x) < LANE_SPAN)
    {
        float course = across + MEANDER_A1 * sin(along * MEANDER_K1 + MEANDER_P1) + MEANDER_A2 * sin(along * MEANDER_K2 + MEANDER_P2);
        float lane = (1.0 - smoothstep(LANE_HALF, LANE_HALF + 0.6 + footprint, abs(course - VillageRiver.y * LANE_OFFSET)))
            * (1.0 - smoothstep(LANE_SPAN * 0.6, LANE_SPAN, abs(along - VillageRiver.x)));
        albedo = lerp(albedo, LaneColor * (0.85 + 0.3 * tussock), lane * (1.0 - steep));
    }

    //The gravel bars beside the water, pale and uneven
    float bar = 1.0 - smoothstep(RiverHalfWidth + 3.0, RiverHalfWidth + 10.0, d + 3.5 * CloudNoise(p * 0.08 + 5.5));
    albedo = lerp(albedo, GravelColor * (0.85 + 0.3 * tussock), bar);

    float3 color = albedo * light;

    //--- The water ---------------------------------------------------------------------------------------
    //Deep and nearly black under its reflection, which is the whole of how a river reads at dusk: a bright line of
    //the sky laid in the dark land. Wind ripples in two drifting octaves break it, flattened to a mirror as they near
    //the pixel; the sky is the dome as it is drawn (FarField.fxh's table) where the scene hands one over; and where the
    //reflection looks at the crater it carries the eruption's red, as every reference looking back over water does.
    [branch]
    if (d < RiverHalfWidth + 1.0)
    {
        float3 view = normalize(CameraPosition - worldPosition);
        float wet = 1.0 - smoothstep(RiverHalfWidth - 0.4 - footprint * 0.5, RiverHalfWidth + footprint * 0.5, d);
        float3 r1 = CloudNoiseD(p * 0.3 + VolcanoTime * float2(0.04, 0.07));
        float3 r2 = CloudNoiseD(p * 1.1 - VolcanoTime * float2(0.09, 0.02));
        float2 slope = (r1.yz * 0.3 + r2.yz * (1.1 * 0.35)) * (0.12 * saturate(1.0 - footprint * 0.6));
        float3 waterNormal = normalize(float3(-slope.x, 1.0, -slope.y));
        float3 reflected = reflect(-view, waterNormal);
        float fresnel = 0.02 + 0.98 * pow(1.0 - saturate(dot(waterNormal, view)), 5.0);

        //The ripples' slopes throw a river's reflection down towards the horizon's glow (a calm river at dusk is a band of
        //the brightest sky there is), so it is read a little lower than the mirror direction
        float lookUp = reflected.y * 0.7;
        float3 sky = lerp(HorizonColor, ZenithColor, saturate(lookUp * 2.5));
        [branch]
        if (FarFade.y > FarFade.x)
            sky = lerp(FarSkyAt(lookUp), ZenithColor, saturate((lookUp - 0.3) * 2.0));

        float3 crater = float3(ConeCenterXZ.x, VolcanoLevelY + ConeHeight - CraterDepth * 0.5, ConeCenterXZ.y);
        float fire = pow(saturate(dot(reflected, normalize(crater - worldPosition))), 90.0);

        float3 water = WaterColor * light + sky * fresnel + lerp(LavaCool, LavaHot, 0.2) * (fire * WaterFire);
        color = lerp(color, water, wet);
    }

    return color;
}

//The last step to the sky (#1164): FarFadeToSky's (FarField.fxh), over the same distances, but to the sky as it is DRAWN
//behind the point - the dome (FarSky) with the deck closed over it as Sky.fx closes it, from nothing at the skyline to its
//full cover CloudHorizonFade up, the deck at its mean (Forest.fx's ForestSkyBehind, #1121, says why each term). FarSky is the
//dome without its deck: the far ranges stand a few degrees over the skyline, where the deck has begun to close, and faded
//to the dome alone they stood paler than the lid round them, pale silhouettes along every horizon of a night scene. Ground
//below the skyline, where the deck is not drawn, ends in FarSky as every other ground does, so the land's end still cannot
//show (#551).
float3 VolcanoFadeToSky(float3 color, float3 worldPosition)
{
    [branch]
    if (FarFade.y > FarFade.x)
    {
        float3 toPixel = worldPosition - CameraPosition;
        float dist = length(toPixel);
        float directionY = toPixel.y / max(dist, 1e-3);
        float deck = saturate(saturate(CloudCoverageBias * CloudCoverageGain) * CloudOpacity) * smoothstep(0.0, CloudHorizonFade, directionY);
        color = lerp(color, lerp(FarSkyAt(directionY), CloudShadowColor, deck), smoothstep(FarFade.x, FarFade.y, dist));
    }

    return color;
}

//Whether a pixel is shaded at all: not where the far fade has all but finished (FarField.fxh), where the ground is the
//sky behind it to within a hundredth whatever is shaded there (#748: the land's ranges stand where the dome was). Worked
//out again at each branch rather than held, since anything held is live through the field's branch, the register peak.
bool Shaded(float3 worldPosition)
{
    return FarFade.y <= FarFade.x || smoothstep(FarFade.x, FarFade.y, length(CameraPosition - worldPosition)) < SKY_TAKES_OVER;
}
