//Mars.fx's ground as it is lit (#1317): the mesas' strata, the bake's relief, the slabs and their cracks, every field
//the ground is made of (MarsGroundFields) and the light over them (MarsLight).

// * The MESAS' strata: layers of pale and dark sediment banded by height, the band wobbling a little so it does not read
//   as ruled lines, blended in with how far up the landform a point stands - the plain at their feet stays rust, their
//   dusty tops lighten.
float3 MarsStrata(float3 rust, float3 worldPosition, float3 baseNormal, float mesa, bool detail)
{
    //The wobble's noise is the reduced program's third cut: without it the bands are ruled lines, which at
    //the mesas' distance and haze Low's player will not tell apart.
    float wobble = detail ? GradientNoise2(worldPosition.xz * 0.02) * 2.5 : 0.0;
    float band = sin(worldPosition.y * StrataFrequency + wobble) * 0.5 + 0.5;
    float3 strata = lerp(StrataColorDark, StrataColorPale, band * band);
    float cliff = 1.0 - smoothstep(0.55, 0.95, baseNormal.y);
    return lerp(rust, lerp(RustColorPale, strata, cliff), saturate(mesa * 1.6));
}

//The bake's relief (#1100): PerturbNormalFromHeight on a texel's own differences (ddx_fine) rather than its 2 x 2 quad's,
//which would hold one tilt over every two texels and step what the bake keeps of the relief (the stone mounds' face) in
//blocks. OpenGL ES has no fine derivative and never bakes, so there the name only has to compile.
#if OPENGL
float3 MarsBakeRelief(float3 normal, float3 worldPosition, float height)
{
    return PerturbNormalFromHeight(normal, worldPosition, height);
}
#else
float3 MarsBakeRelief(float3 normal, float3 worldPosition, float height)
{
    float3 dpdx = ddx_fine(worldPosition);
    float3 dpdy = ddy_fine(worldPosition);

    float3 r1 = cross(dpdy, normal);
    float3 r2 = cross(normal, dpdx);

    float determinant = dot(dpdx, r1);
    float3 surfaceGradient = sign(determinant) * (ddx_fine(height) * r1 + ddy_fine(height) * r2);

    return normalize(max(abs(determinant), 1e-4) * normal - surfaceGradient);
}
#endif

//How far apart the base normal's taps of the height field stand (MarsGroundFields)
static const float MARS_TAP = 1.5;

//The mesas' own three taps (#1100): their slope at a point and how far up one the point stands, as MarsGroundFields adds
//them into the height field's. The bake leaves them out of the slope it keeps and MarsGroundBaked takes them per pixel: a
//cliff stands on a few texels of a map laid flat, and its tilt and its bands came out of them as a comb.
float2 MarsMesaSlope(float2 p, out float mesa)
{
    float mesaX, mesaZ;
    float m = MesaField(p, mesa);
    return float2(MesaField(p + float2(MARS_TAP, 0.0), mesaX) - m, MesaField(p + float2(0.0, MARS_TAP), mesaZ) - m) / MARS_TAP;
}

//Whether a point is near enough the mesas' ring for them to have any share in its taps (MarsHeight)
bool MarsNearMesas(float2 p)
{
    return length(p) > MesaInnerRadius - 2.0 * MARS_TAP;
}

//How much a crack darkens a slab, and how much a stone mound of the height field dims the rust it is made of and how much
//of the basalt it takes: MarsGroundFields lays them, and MarsGroundBaked lays the cracks over the bake (#1100)
static const float MARS_CRACK_DARKEN = 0.3;
static const float MARS_MOUND_DIM = 0.93;
static const float MARS_MOUND_BASALT = 0.1;

//The slabs' cracks: a noise's zero-crossings - a connected web of thin lines - faded out before they could shimmer. A
//crack is 0.08 to 0.16 units wide, one or two of the bake's texels near the arena, so the baked ground lays it per pixel
float MarsSlabCrack(float2 xz, float footprint)
{
    return (1.0 - smoothstep(0.0, 0.07, abs(GradientNoise2(xz * 0.85 + 5.0)))) * saturate(1.0 - footprint * 3.0);
}

//The bake's band limit's knee (#1100). A pixel's fade begins at once, since a point sample shimmers more as a crest nears
//it; a texel's sample holds a ripple's or the coarse grain's whole contrast until the texel nears what it can carry, and
//the mips do the rest at the lens. So the bake's fade ends where the pixel's does and holds the whole term up to half
//that: the ripples on every texel within about 55 of the arena, the coarse grain within 85. Faded as a pixel's, a ripple
//40 to 60 out would keep a half to three quarters of its contrast in the map, where the lens's own fade keeps nearly all.
static const float MARS_BAKE_KNEE = 2.0;

//What the ground is at a point before the light falls on it (#1100): MarsGroundFields works it out, MarsLight lights it.
//One body for the three programs that need it - the exact ground (MarsGroundAt), the bake (MarsBakePS) and the ground
//that reads the bake (MarsGroundBaked) - so the bake cannot drift from the ground it stands in for.
struct MarsGround
{
    float3 Albedo;
    float3 Normal;       //the shading normal
    float3 BaseNormal;   //the height field's own: the sun shadow's bias, the mesas' cliffs
    float Sun;           //how much of the sun a big crater's rim leaves (BigCraterSample.Sun)
    float Occlusion;     //the share of the sky a big crater's walls hide
    float Mesa;          //how far up a mesa the point stands, 0..1 (MesaField)
    float RockMask;      //where the stone lattice's mounds stand
    float Slab;          //where pale bedrock shows through
    float GrainShare;    //how much of the albedo the near grain still reaches once the sand and the slabs are laid
};

//The rust at a point of the ground: the plain's own (MarsTerrain) or the bank against the island's drum (MarsBankPS, #983),
//whose surface is its mesh's. Both literals at each entry point, so each is a program of its own; the bank's keeps the
//plain's gradient, which it blends to at its edge. `baking` (a literal too) is the bake's (#1100, MarsBakePS): it leaves
//out what is finer than a texel of the bake - the fine relief, the small craters' relief, the rover's tracks, the fine
//grain, the gravel and the slabs' cracks - and the mesas' strata, which follow the height of the pixel itself;
//MarsGroundBaked adds those back per pixel. ⚠ What it keeps is band-limited against the texel's footprint, which near the
//lens is several pixels': faded as a pixel's, a term reaches the lens with less contrast than the exact ground gives it
//there. The ripples and the coarse grain fade with MARS_BAKE_KNEE; the stone mounds' face keeps the pixel's fade, its
//finest octave at a half to two thirds of its contrast 30 to 50 units out.
MarsGround MarsGroundFields(float3 worldPosition, float3 meshNormal, bool onBank, bool detail, bool baking)
{
    float footprint = length(fwidth(worldPosition.xz));

    //The base normal, taken PER PIXEL from the height field's own gradient (three taps) rather than
    //interpolated from a per-vertex normal - every terrain scene's rule.
    float e = MARS_TAP;
    float ejecta, ejectaX, ejectaZ, rockShape, rockShapeX, rockShapeZ;
    float h = MarsHeight(worldPosition.xz, ejecta, rockShape);
    float hx = MarsHeight(worldPosition.xz + float2(e, 0.0), ejectaX, rockShapeX);
    float hz = MarsHeight(worldPosition.xz + float2(0.0, e), ejectaZ, rockShapeZ);

    //The mesas' share of the three taps, only where the ring can have any (see MarsHeight)
    float mesa = 0.0;
    [branch]
    if (length(worldPosition.xz) > MesaInnerRadius - 2.0 * e)
    {
        float mesaX, mesaZ;
        h += MesaField(worldPosition.xz, mesa);
        hx += MesaField(worldPosition.xz + float2(e, 0.0), mesaX);
        hz += MesaField(worldPosition.xz + float2(0.0, e), mesaZ);
    }

    //The big craters once, their gradient in closed form (BigCraters): the taps above leave them out
    BigCraterSample big = BigCraters(worldPosition.xz, SunDirection);

    float2 slope = float2(hx - h, hz - h) / e + big.Gradient;
    float3 baseNormal = normalize(float3(-slope.x, 1.0, -slope.y));

    //On the bank: the plain's normal where it lies thin and the bank's where it is deep, so its edge, where it goes
    //under the plain, draws no line in the light; and the small craters and the fresh rims under it buried with it
    //(the Moon's drift, #983). No paler pigment: on Mars a paler bank read as a tan ring round the island (#646)
    float buried = 0.0;
    if (onBank)
    {
        buried = saturate((worldPosition.y - (h + big.Height)) * 1.6);
        baseNormal = normalize(lerp(baseNormal, meshNormal, buried));
    }

    //Fine surface: the small craters (SmallCraterLayer) plus an isotropic fine relief, both band-limited against the footprint.
    float smallEjecta;
    float smallCraters = SmallCraterLayer(worldPosition.xz, smallEjecta) * saturate(1.0 - footprint * (2.0 / 5.0)) * (1.0 - buried);

    float relief = baking ? 0.0 : Fbm2BandLimited(worldPosition.xz * 1.7, 3, footprint * 1.7);

    //The rock's own face, height-folded (Outback's rule: a field of XZ alone is constant down a vertical
    //flank, and a boulder is mostly flank). Only blended in where the stone field actually stands, and faded in over the
    //mound's foot as the mound rises (#1167): a mask that went from nothing to whole between 1.2 and 1.1 radii (RockLayer's
    //d1) drew every mound as a flat disc of dimmer, rougher ground with a hard rim - discs over about a fifth of the plain
    //past the clearing, which read as more craters once the craters were thinned, and cut the rover's ruts at their edge.
    //Now it is a fifth at 1.1 radii, two fifths at the apron's top (1.0) and whole from 0.7 to 0.8 in.
    float rockMask = smoothstep(0.1, 0.9, rockShape);
    float rockSurface = Fbm2BandLimited(worldPosition.xz * 0.42 + worldPosition.y * 0.24, 3, footprint * 0.42);

    //The rover's tracks (#745, RoverTracks.fxh): pressed into the regolith, never over a rock or the island's bank. The
    //full program's: the reduced one keeps its budget (the drifts and slabs go the same way, below). Not baked: a rut and
    //its cleats are finer than the bake's texel (MarsGroundBaked presses them per pixel)
    TrackPrint track;
    track.Height = 0.0;
    track.Disturbed = 0.0;
    if (detail && !baking) track = RoverTrack(worldPosition.xz, footprint);
    float trackShare = (1.0 - rockMask) * (1.0 - buried);

    //The small craters' relief is not baked either (their ejecta is): a rim is a few texels wide, and a normal taken off
    //a few texels draws it as a smudge of blocks (MarsGroundBaked tilts it per pixel)
    float bump = lerp((baking ? 0.0 : smallCraters * (MicroReliefStrength * 3.0)) + relief * MicroReliefStrength
        + track.Height * trackShare, rockSurface * RockRelief, rockMask);
    float3 normal = baking ? MarsBakeRelief(baseNormal, worldPosition, bump) : PerturbNormalFromHeight(baseNormal, worldPosition, bump);

    ejecta = max(max(ejecta, smallEjecta * 0.5), big.Ejecta) * (1.0 - buried);

    //--- The rust colour -----------------------------------------------------------------------------
    //Rust on rust, but never one rust: broad albedo patches, pale fresh ejecta on crater rims, and a
    //per-pixel grain close up - the Moon's cascaded three-octave field, carried over unchanged (only the
    //colour it modulates is Mars's own).
    float broad = GradientNoise2(worldPosition.xz * 0.021);

    //The broad patches gentle (#775: the owner's "blotches" - every rover frame is one muted tone across the plain)
    float3 rust = lerp(RustColor, RustColorPale, saturate(broad * 0.8 + 0.45));

    rust = lerp(rust, RustColorPale * 1.18, saturate(ejecta * EjectaBrightness));
    rust *= 1.0 - TRACK_DARKEN * track.Disturbed * trackShare;

    //The coarse grain is SMOOTH NOISE, not a hash per cell, since the skyline pass: it was two hashes held
    //constant over a 1.3- and a 5.5-unit square, stepping at their edges, and they drew a visible checkerboard
    //of tiles across the near plain - the "blocky ground" the flat Mars read as close up. The 5.5-unit term is
    //gone outright rather than smoothed, the sand drifts and the slabs now carrying variation at that scale.
    //The fine grain stays a hash, being sub-pixel by the time its cells could show.
    float knee = baking ? MARS_BAKE_KNEE : 1.0;
    float grainFine = saturate(1.0 - footprint * 96.0);
    float grainCoarse = saturate((1.0 - footprint * 1.5) * knee);
    float coarse = detail ? GradientNoise2(worldPosition.xz * 0.75 + 17.0) * 1.2 * grainCoarse : 0.0;
    float fine = baking ? 0.0 : NoiseHash22(floor(worldPosition.xz * 48.0)).x * grainFine;
    rust *= 1.0 + GrainStrength * (fine + coarse);

    //--- The ground's own materials ------------------------------------------------------------------
    //Three things a rover photograph shows on a plain besides rust and stones, each read off the references
    //rendered for this pass.
    //
    // * Dark basaltic sand lying in DRIFTS on the flats - long streaks along the prevailing wind, not blobs -
    //   and only where the ground is level: sand does not hold on a crater wall or a boulder.
    //Wide, so a patch thins out up a crater's wall instead of stopping on it (#775: the owner's "torn" areas)
    float level = smoothstep(0.78, 0.97, baseNormal.y);
    float slabShare = 0.0, grainShare = 1.0;
    [branch]
    if (detail)
    {
    float2 drift = float2(dot(worldPosition.xz, float2(0.81, 0.59)) * 0.35, dot(worldPosition.xz, float2(-0.59, 0.81)));
    //Soft-edged, so a drift fades into the plain rather than stopping on a line (#775)
    float sandField = GradientNoise2(drift * 0.060);
    float sand = smoothstep(0.30 - SandCoverage, 0.70 - SandCoverage, sandField) * level;

    // * Pale bedrock SLABS where the dust is thin: flat plates the colour of dry clay, broken by dark cracks
    //   (MarsSlabCrack).
    float slabField = GradientNoise2(worldPosition.xz * 0.055 + 23.0);
    float slab = smoothstep(0.52 - SlabCoverage, 0.60 - SlabCoverage, slabField) * level * (1.0 - sand);
    float crack = 0.0;
    [branch]
    if (!baking && slab > 0.001)
        crack = MarsSlabCrack(worldPosition.xz, footprint);

    //Wind ripples across the drift - fine crests square to the wind, which is what tells sand from a shadow
    //lying on the plain. Wobbled by a slower sine across them so they are not ruled lines (a noise did it first,
    //for a cost the eye could not tell apart), band-limited so they are gone long before a crest could shrink
    //to a pixel (or, baked, to what a texel can carry: MARS_BAKE_KNEE).
    float rippleFade = saturate((1.0 - footprint * 2.2) * knee);
    float ripple = sin(dot(worldPosition.xz, float2(0.81, 0.59)) * 3.1
        + sin(dot(worldPosition.xz, float2(-0.59, 0.81)) * 0.45) * 1.8 + broad * 6.0);
    rust = lerp(rust, SandColor * (1.0 + 0.25 * broad) * (1.0 + 0.12 * ripple * rippleFade), sand * 0.85);
    rust = lerp(rust, SlabColor * (1.0 - MARS_CRACK_DARKEN * crack), slab);
    slabShare = slab;
    grainShare = (1.0 - sand * 0.85) * (1.0 - slab);

    // * GRAVEL (#775): every rover frame's plain is carpeted with small dark stones, scattered by a power law - many
    //   pebbles, few cobbles. A jittered point a cell, most cells empty, dark basalt, faded out before it is a pixel, and
    //   not evaluated at all past that (the branch is coherent across the frame: the footprint grows with distance).
    //   Not baked: a pebble is finer than the bake's texel (MarsGroundBaked lays it per pixel).
    [branch]
    if (!baking && footprint < 1.0 / 6.0)
    {
        float2 pebbleCell = floor(worldPosition.xz * 1.3);
        float2 pebbleRoll = NoiseHash22(pebbleCell + 41.0);
        float pebbleSize = 0.05 + 0.16 * pebbleRoll.y * pebbleRoll.y;
        //The hash is -1..1: jittered no further than keeps the largest pebble (0.21) inside its own cell, the only one evaluated
        float2 pebbleAt = (pebbleCell + 0.5 + 0.22 * NoiseHash22(pebbleCell + 7.0)) / 1.3;
        float pebble = step(0.62, pebbleRoll.x) * (1.0 - smoothstep(pebbleSize * 0.6, pebbleSize, length(worldPosition.xz - pebbleAt)))
            * saturate(1.0 - footprint * 6.0) * (1.0 - slab) * (1.0 - buried);
        rust = lerp(rust, BoulderColorDeep * 1.6, pebble * 0.85);
    }
    }

    // * The MESAS' strata (MarsStrata). `mesa` came out of the height field's own centre tap, so the landform is not
    //   evaluated a fourth time here. Not baked: the bands follow the pixel's own height, which a texel up a cliff
    //   spans many of (MarsGroundBaked lays them).
    [branch]
    if (!baking && mesa > 0.001)
        rust = MarsStrata(rust, worldPosition, baseNormal, mesa, detail);

    //--- The stones ----------------------------------------------------------------------------------
    //Dark volcanic basalt, not more of the ground's own rust - the one thing on the plain that is not
    //red, dusted where the sun catches it. A real rover photograph's whole reason a stone field reads as
    //ROCK rather than as lumps of the dust it stands in.
    float3 boulder = lerp(BoulderColorDeep, BoulderColorBright, saturate(broad * 0.6 + rockSurface * 0.9 + 0.45));

    //The height field's stones are mounds of the plain's own dust now (#775): coloured basalt they were low dark mounds the
    //grid gave no silhouette, and from any distance dark ovals, holes in the ground. The rock is MarsBackdrop's geometry.
    MarsGround ground;
    ground.Albedo = lerp(rust, lerp(rust * MARS_MOUND_DIM, boulder, MARS_MOUND_BASALT), rockMask);
    ground.Normal = normal;
    ground.BaseNormal = baseNormal;
    ground.Sun = big.Sun;
    ground.Occlusion = big.Occlusion;
    ground.Mesa = mesa;
    ground.RockMask = rockMask;
    ground.Slab = slabShare;
    ground.GrainShare = grainShare;
    return ground;
}

//The light on a point of the ground and the air between it and the lens: what moves (the clouds' shadow, the sun's
//shadow map) and what the lens decides (the haze), so no bake can hold it (#1100)
float4 MarsLight(float3 worldPosition, MarsGround ground)
{
    float dist = distance(CameraPosition, worldPosition);

    //--- Lighting ------------------------------------------------------------------------------------
    float sunlight = CloudSunlight(worldPosition, SunDirection);

    //The sun's cast shadows (#471), into the same sunlight factor the clouds dim, so everything read off it
    //is shadowed at once. What casts here: the island and the gun on the rust.
    [branch]
    if (ShadowStrength > 0.0)
        sunlight *= SunShadow(worldPosition, ground.BaseNormal, SunDirection);

    //And inside the big craters, the rim's shadow and the walls' share of the sky (BigCraterLayer)
    sunlight *= ground.Sun;

    float ndotl = saturate(dot(ground.Normal, SunDirection));

    //Hemisphere sky light: up-facing ground takes the zenith, faces turned to the skyline take the horizon
    float3 skyAmbient = lerp(HorizonColor, ZenithColor, saturate(ground.Normal.y * 0.5 + 0.5)) * (1.0 - ground.Occlusion);

    float3 color = ground.Albedo * (skyAmbient * AmbientStrength + SunColor * ndotl * sunlight);

    //--- The air -------------------------------------------------------------------------------------
    //Aerial perspective through rust dust, the outback's own two-stage fade: the mid-distance keeps Mars's
    //own colour (a dome's own horizon colour alone would paint the far plain whatever hue that dome
    //happens to be), and the last stretch arrives at the dome's exact HorizonColor so the mesh's edge
    //never shows as a seam against a sky it does not match. No heat shimmer: Mars' thin, cold CO2
    //atmosphere does not refract light the way the Sahara's hot ground does.
    float3 skyLight = HorizonColor + SunColor * 0.35;
    float skyLuminance = dot(skyLight, float3(0.2126, 0.7152, 0.0722));

    float3 dustLit = HazeTint * lerp(skyLuminance.xxx, skyLight, 0.45);

    float haze = saturate(dist / HorizonHazeDistance);

    color = lerp(color, dustLit, DustStrength * haze * haze);
    color = lerp(color, HorizonColor, haze * haze * haze * haze);

    return float4(FarFadeToSky(color, worldPosition), 1.0);
}

//The ground worked out in full at the pixel: every tier's on OpenGL ES, Low's and Medium's, and High's and Ultra's
//wherever the bake does not reach (MarsBackdrop.DrawsBaked)
float4 MarsGroundAt(float3 worldPosition, float3 meshNormal, bool onBank, bool detail)
{
    return MarsLight(worldPosition, MarsGroundFields(worldPosition, meshNormal, onBank, detail, false));
}
