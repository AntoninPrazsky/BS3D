//THE GRASS STANDING UP (#1340): blades near the lens on High and Ultra, drawn over the field's own grass (MeadowField) and
//fading into it with distance. MeadowBlades.cs lays the cells and says how the rings hand over; this is what one blade is.
//DirectX only (Meadow.fx includes it under !OPENGL): the phone's tiers never draw it, and its vertex program is the field's
//arithmetic three times over.
//
//⚠ A blade stands on the ground that is DRAWN, not on the field's function: the camera grid's own triangle
//(CoarseGridHeight) and, where the brook's and the pond's patch is drawn, the cut eased onto it as the patch's vertices are
//(PatchWeight). A blade stood on the function between two of the grid's vertices hangs in the air or is buried by as much
//as the triangle leaves the function, which on the hills is tenths of a unit.

float4 BladeRing;      //x a cell's width; y and z the lens' distance at which this ring's blades begin and end (each eased over
                       //the last fifth before it); w the distance out to which every cell keeps all its blades, past which a
                       //blade survives for w over the distance (MeadowBlades.KeepAll)
float2 BladeOrigin;    //the cell under the lens, in this ring's cells
float BladePixel;      //the world width of one of the target's pixels at a unit's distance: no blade is drawn thinner
float BladeSalt;       //this ring's own salt: the rings share integer cell coordinates

static const float BLADE_HEIGHT = 0.65;     //world units, before the roll (0.5 to 1.6 of it) and the patches of taller grass
static const float BLADE_WIDTH = 0.04;      //at the root, before the roll (0.6 to 1.6 of it, most of them narrow)
static const float BLADE_SINK = 0.06;       //the root under the ground, so no blade shows where it leaves it
static const float BLADE_LEAN = 0.35;       //the most a blade leans of its own, a share of its height
static const float BLADE_FADE = 5.0;        //a blade shrinks away over the last 1/BLADE_FADE of the distance its roll keeps it to
static const float BLADE_ROOT_SKY = 0.85;   //how much of the sky a blade's root sees, down among the others: the ground under
                                            //them sees all of it, and in a shadow a darker root read as black stubble on it
static const float BLADE_ROOT_SUN = 0.4;    //and of the sun: the sward shades its own lower half
static const float BLADE_ROOT_SHADE = 0.7;  //how dark a blade's own green is at the root against its middle
static const float BLADE_REACH = 3.2;       //world units a blade reaches from the point the cull projects: the tallest stalk, bent
                                            //(BLADE_HEIGHT x 1.6 x 1.5 x 1.9, about 3.0)

struct BladeVertexInput
{
    float4 Blade : POSITION0;  //x which of its cell's blades, y how far up it (0 the root, 1 the tip), z which edge (-1, 1; 0 the tip)
    float2 Cell : TEXCOORD1;   //the instance: its cell, in this ring's cells from BladeOrigin
};

struct BladeVertexOutput
{
    float4 Position : SV_POSITION;
    float3 WorldPosition : TEXCOORD0;
    float3 Color : TEXCOORD1;   //the blade's albedo here, darker at the root and paler at the tip
    float4 Light : TEXCOORD2;   //x the sun its root stands in (the clouds), y the sky it sees, z how far up it, w unused
    float3 Face : TEXCOORD3;    //the blade's face, either side
    float2 Root : TEXCOORD4;    //its root, where the shade map is read
};

//Nothing: every vertex of a blade that is not drawn lands on one point behind the near plane, so its triangles are thrown away
//whole before any pixel
static const float4 BLADE_NONE = float4(0.0, 0.0, -1.0, 1.0);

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

BladeVertexOutput MeadowBladesVS(BladeVertexInput input)
{
    BladeVertexOutput output = (BladeVertexOutput)0;
    output.Position = BLADE_NONE;

    float cell = BladeRing.x;
    float2 worldCell = BladeOrigin + input.Cell;
    HASH seed = HashSalt(HashCell(worldCell), HASH_SALT(BladeSalt + input.Blade.x));
    HASH seed2 = HashSalt(seed, 1u);
    HASH seed3 = HashSalt(seed, 2u);
    float2 root = (worldCell + float2(HashBits(seed, 0u, 10u), HashBits(seed, 10u, 10u))) * cell;

    //How far it is, off the field's own height (the drawn ground is a few hundredths off it here), and how much of it stands
    //there. Past KeepAll a blade survives for KeepAll over the distance, by its own roll, and shrinks away over the last
    //fifth of the distance it stands to: a band that is a fraction of what is kept, not a fixed width, so the grass the kept
    //blades make, their sizes summed, stays in proportion to their count. Across the fifth before a ring begins and before it
    //ends EVERY blade of it grows in or shrinks away together (the ease scales the size, never the count): an ease folded
    //into what is kept narrowed a blade's band there to millimetres, and whole blades came and went. MeadowBlades says why the
    //rings' sum is continuous.
    float field = GroundHeight(root);
    float range = distance(CameraPosition, float3(root.x, field, root.y));
    float ease = saturate((range - 0.8 * BladeRing.y) / max(0.2 * BladeRing.y, 1e-3))
        * (1.0 - saturate((range - 0.8 * BladeRing.z) / (0.2 * BladeRing.z)));
    float keep = saturate(BladeRing.w / max(range, 1e-3));
    float presence = saturate((keep - HashBits(seed, 20u, 8u)) * BLADE_FADE / max(keep, 1e-3)) * ease;
    [branch]
    if (presence <= 0.0) return output;

    //Off the lens' frustum: the root further past a side than a blade reaches, or behind the lens. A world offset h moves a
    //point's clip x by up to the projection's scale times h and its w by up to h, at any distance, so the margin is the
    //scale plus one, times the reach: that holds for a narrowed lens (aiming) and a wide ultrawide one alike. A fixed margin
    //let the blades by a low lens vanish off the frame's bottom, and the scale alone is short where it is under one
    float4 rough = mul(mul(float4(root.x, field + 0.4, root.y, 1.0), View), Projection);
    [branch]
    if (rough.w < -BLADE_REACH || abs(rough.x) > rough.w + (Projection[0][0] + 1.0) * BLADE_REACH
        || abs(rough.y) > rough.w + (Projection[1][1] + 1.0) * BLADE_REACH)
        return output;

    //Not on the island or its bank, the trodden path, or the bare ground round the knoll's tree, and shorter on the worn
    //verge and round the tree's patch: MeadowField's own edges, its ragged noise with them
    float lateral = abs(PathLateral(root));
    float treeDistance = distance(root, KnollCentre);
    float ragged = PATH_RAGGED * GradientNoise2(root * 0.9);
    [branch]
    if (length(root) < IslandHoleRadius + 0.6 || lateral + ragged < PathWidth * 0.55 || treeDistance + 2.0 * ragged < TREE_BARE + 0.2)
        return output;
    float worn = min(smoothstep(PathWidth * 0.5, PathWidth * 1.9, lateral + ragged),
        smoothstep(TREE_BARE, TREE_WORN, treeDistance + 2.0 * ragged));

    //THE GROUND IT STANDS ON (StandingGround), and none by the water, on its gravel or on a bank too steep for turf
    float bare, sunk;
    float ground = StandingGround(root, bare, sunk);
    [branch]
    if (bare > 0.0) return output;

    //THE BLADE: its own height, width, facing and lean off its rolls, taller in patches, short on the verge, shrinking away
    //as its ring lets it go, and never thinner than a pixel
    //Taller in patches some tens of units across and with a stalk standing out of it here and there, one in sixteen: a sward
    //of one height reads as a carpet
    float tall = 0.5 + saturate(GradientNoise2(root * 0.22 + 3.3) * 0.6 + 0.5);
    tall *= 1.0 + 0.9 * step(0.9375, HashBits(seed3, 12u, 4u));
    float heightRoll = HashBits(seed, 28u, 4u) * 0.75 + HashBits(seed2, 0u, 4u) * 0.25;
    float height = BLADE_HEIGHT * (0.5 + 1.1 * heightRoll * heightRoll) * tall * lerp(0.3, 1.0, worn) * presence;
    float widthRoll = HashBits(seed2, 4u, 6u);
    float width = max(BLADE_WIDTH * (0.6 + widthRoll * widthRoll) * presence, BladePixel * range);

    float yaw = HashBits(seed2, 10u, 10u) * 6.2831853;
    float3 across = float3(cos(yaw), 0.0, sin(yaw));
    float3 face = float3(-across.z, 0.0, across.x);

    //The wind: the field's own gusts lay it over downwind (MeadowField darkens the grass by the same field, so the bend and
    //the band agree), and every blade flutters on its own
    float gust = WindGust(root, WindDirection, MeadowTime, WindRippleFrequency,
        WindRippleSpeed / max(WindRippleFrequency, 1e-4), BladePixel * range);
    float flutter = sin(MeadowTime * (1.8 + 1.4 * HashBits(seed2, 20u, 6u)) + 6.2831853 * HashBits(seed2, 26u, 6u));
    float3 downwind = float3(WindDirection.x, 0.0, WindDirection.y);
    float3 bend = height * (face * (BLADE_LEAN * (HashBits(seed3, 0u, 4u) * 2.0 - 1.0))
        + downwind * (0.1 + 0.18 * (gust * 0.5 + 0.5) + 0.04 * flutter));

    float t = input.Blade.y;
    float3 base = float3(root.x, ground - BLADE_SINK, root.y);
    float bent = saturate(length(bend) / max(height, 1e-4));
    float3 worldPosition = base + float3(0.0, (height + BLADE_SINK) * t * (1.0 - 0.3 * bent * t), 0.0) + bend * (t * t)
        + across * (0.5 * width * input.Blade.z * pow(saturate(1.0 - t), 0.8));

    output.Position = mul(mul(float4(worldPosition, 1.0), View), Projection);
    output.WorldPosition = worldPosition;
    output.Root = root;
    //The face tips back as the blade bends: the bend's own slope at this height, off the upright
    output.Face = normalize(face - normalize(bend + 1e-5) * (2.0 * t * bent));

    //ITS COLOUR: the field's green at its root, term for term as MeadowField takes it (the patches, the dry ground, the
    //clumps and the gust), so the blades and the grass under them are one meadow; then the blade's own shade, a dry one
    //in eight, and the light tip
    float patch = CloudNoise(root * 0.15) * 0.5 + 0.5;
    float3 grass = lerp(GrassColorDark, GrassColor, patch);
    float dry = saturate(CloudNoise(root * 0.043 + 17.3) * 0.5 + 0.5);
    grass = lerp(grass, grass * float3(1.20, 1.03, 0.62), GrassDryPatchStrength * dry * dry);
    float2 clumpDomain = root / max(GrassClumpSize, 1e-3);
    float clumpShade = GradientNoise2(clumpDomain * 0.7 + 5.1);
    float patchShade = GradientNoise2(clumpDomain * 0.23 + 11.9);
    grass *= 1.0 + GrassClumpStrength * (0.32 * clumpShade + 0.22 * patchShade + 0.03);
    grass = lerp(grass, grass * float3(1.10, 1.0, 0.82), GrassClumpStrength * saturate(clumpShade));
    grass *= 1.0 + gust * WindRippleStrength;
    //Each blade its own shade, a deep blue-green one in five and a dry one in eight: a sward is never one green
    grass *= 0.85 + 0.35 * HashBits(seed3, 4u, 4u);
    float kind = HashBits(seed3, 8u, 4u);
    grass = lerp(grass, grass * float3(0.75, 0.9, 0.82), step(kind, 0.1875));
    grass = lerp(grass, grass * float3(1.3, 1.08, 0.5), 0.55 * step(0.875, kind));
    output.Color = lerp(grass * BLADE_ROOT_SHADE, grass, saturate(t * 2.5));
    output.Color = lerp(output.Color, lerp(grass, GrassTipColor, 0.6), GrassTipStrength * t * t);

    output.Light = float4(CloudSunlight(base, SunDirection), lerp(BLADE_ROOT_SKY, 1.0, t), t, 0.0);
    return output;
}

float4 MeadowBladesPS(BladeVertexOutput input) : COLOR
{
    float3 worldPosition = input.WorldPosition;
    float3 toCamera = normalize(CameraPosition - worldPosition);
    float t = input.Light.z;

    //The shade the planting lays (#1340, the field's ShadeMap): read at the root, where the pool round a trunk's foot is
    float2 planted = float2(1.0, 1.0);
    [branch]
    if (ShadeFrame.z > 0.0)
    {
        float2 shadeUv = (input.Root - ShadeFrame.xy) * ShadeFrame.z;
        float2 inside = step(abs(shadeUv - 0.5), 0.5);
        planted = lerp(planted, tex2Dlod(ShadeLinear, float4(shadeUv, 0.0, 0.0)).xy, inside.x * inside.y);
    }

    float sunlight = input.Light.x * planted.y * lerp(1.0, planted.x, SHADE_POOL_SUN) * lerp(BLADE_ROOT_SUN, 1.0, saturate(t * 1.6));
    [branch]
    if (ShadowStrength > 0.0)
        sunlight *= SunShadow(worldPosition, float3(0.0, 1.0, 0.0), SunDirection);

    //Lit mostly as the field it stands in is (the ground's up), its face turning the light a little: a blade lit by its
    //face alone flickers from bright to dark as it turns, and the field reads as a field of foil
    float3 face = normalize(input.Face);
    face = dot(face, toCamera) < 0.0 ? -face : face;
    float3 normal = normalize(face * 0.45 + float3(0.0, 1.0, 0.0));
    float ndotl = saturate(dot(normal, SunDirection));
    float3 skyAmbient = lerp(HorizonColor, ZenithColor, saturate(normal.y * 0.5 + 0.5));
    float3 color = input.Color * (skyAmbient * AmbientStrength * planted.x * input.Light.y + SunColor * ndotl * sunlight);

    //The field's velvet and glow (MeadowField), for the tips that make them: a blade seen across the field catches the light
    //at its tip as the field's sheen says it does, and the sun behind it comes through
    float grazing = 1.0 - saturate(toCamera.y);
    grazing *= grazing * grazing;
    float3 sheenColor = lerp(input.Color, GrassTipColor, 0.5) + 0.12;
    color += GrassSheenStrength * grazing * sheenColor * (skyAmbient * AmbientStrength + SunColor * (0.35 * sunlight));
    float towardSun = saturate(dot(-toCamera, SunDirection));
    float backlit = towardSun * towardSun;
    backlit *= backlit * backlit;
    color += GrassTranslucency * backlit * sunlight * (0.4 + 0.6 * t) * SunColor * lerp(input.Color, GrassTipColor, 0.6);

    float haze = saturate(distance(CameraPosition, worldPosition) / HorizonHazeDistance);
    color = lerp(color, HorizonColor, haze * haze);
    return float4(FarFadeToSky(color, worldPosition), 1.0);
}

technique MeadowBlades
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MeadowBladesVS();
        PixelShader = compile PS_SHADERMODEL MeadowBladesPS();
    }
};
