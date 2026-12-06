//Outback.fx's plain and formations as they are lit (#1317): the formations' baked shape read back (RockLook), the
//beds' colour and ShadeOutback, the one body the plain's, the bank's and the formations' programs shade with.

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
