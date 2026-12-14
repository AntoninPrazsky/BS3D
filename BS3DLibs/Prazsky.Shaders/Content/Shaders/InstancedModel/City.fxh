//InstancedModel.fx: the city's towers (InstancedCity) - windows laid out per building from world position,
//the facade's plaster and grain, the lamps switching on and off, and the neon city's signs.

//Window layout and look. These are uniforms now, set on every city draw from CitySceneConfig (whose
//defaults reproduce the values that used to be hard-coded here). Only the city technique reads them, so
//leaving them zero for the ball and scene draws is harmless.
//Vertical/horizontal window spacing (world units) and how much of each cell is glass rather than wall:
float WindowPitchY;
float WindowPitchX;
float WindowFillY;
float WindowFillX;

//The raised plaster frame moulding around each pane. A pane cut straight into a flat wall reads as a
//hole in it, not as a window; a real window is set into a frame, and the frame is render carried proud
//of the surrounding wall. The moulding lives between the glass (withinCell < WindowFill) and its outer
//edge (WindowFill + WindowFrameWidth), so it is the same material as the wall -- it catches light and
//casts its own shadow -- rather than a second surface pasted on.
float WindowFrameWidth;
//How high the moulding stands proud of the wall, in world units (0 = no frame, just a flat pane).
float WindowFrameHeight;
//How much the moulding's own relief also SHADES -- the lit top of the bead and the shadow it throws on
//the wall just past it (0 = the normal is tilted and nothing else). The same lesson FacadeGrainShading
//already taught: a tilted normal alone is invisible at a tower's distance, so the bead's height also
//darkens and lightens the render's tone, which at this range is the stronger cue.
float WindowFrameShading;

//What makes a window read as a window from across the arena (#435), drawn from references rendered for it: a
//surround in a tone of its own, a sill under the pane with a lit top and a shadow on the wall below, the
//reveal's shadow along the top of the recessed glass, and glazing bars across the pane. All in world units
//except the tone, a multiple of the wall's own albedo, so the neon city's dark walls keep dark frames.
float WindowFrameTone;
float WindowSillHeight;
float WindowSillOverhang;
float WindowSillShadow;
float WindowSillShading;
float WindowRevealDepth;
float WindowBarWidth;

//Wall border kept clear of glass at every building edge (see CityPS): the grid is laid out per building
//with this margin held at every side, so no window is ever jammed into a corner and every tower matches.
float WindowMargin;

//Fraction of the windows that are lit, and the two colours they are lit with.
float WindowLitFraction;
float3 WindowWarm;
float3 WindowCool;

//How long a window holds one state before deciding again, how much that varies from window to window,
//how many seconds the switch itself takes, and the share of windows that ever change at all (#619).
float WindowHoldSeconds;
float WindowHoldVariation;
float WindowSwitchSeconds;
float WindowRestlessFraction;

//The neon city's share of windows that buzz like a tired tube (#619)
float WindowBuzzFraction;

//How brightly the lit windows glow, and how dark the facade around them is
float CityWindowBrightness;

//Wall clock driving the windows switching on and off, in seconds
float CityWindowTime;

//0 = ordinary city, 1 = neon night city: near-black facades and vivid saturated signs, one hue per tower
float CityNeon;

//The plaster: what the wall between the windows is made of. Its albedo by day and under neon, how far that
//wanders from tower to tower, and the grain of the render itself.
//
//The albedo has to be a real one, and that is not a detail. NEITHER specular term is multiplied by albedo --
//a highlight does not care how dark the surface under it is -- so with a dark facade almost the whole
//brightness of a tower used to BE its white highlight and its grazing sky reflection. Take the shine off a
//dark wall and what is left is a black slab; the albedo comes up in the same change, and the light on the
//wall is then diffuse light, which is what plaster does with it.
float3 FacadeColor;
float3 FacadeNeonColor;
float FacadeColorVariation;

//Peak height of the render's grain in world units, and its base wave count per unit. What makes a wall read
//as plaster is not its BRDF but that the light plays over it: a flat box face takes the light as a flat box
//face however the reflectance is tuned.
float FacadeGrainStrength;
float FacadeGrainFrequency;

//How much that same grain also shades: the ambient it keeps out of its hollows, and the mottling of the
//render's own tone. Without it the grain is invisible at a tower's distance, where a few degrees of normal
//tilt move a matte surface by a percent.
float FacadeGrainShading;

//How the wall answers light against how the glass does (see SurfaceSpecular). The wall is rough and shows
//almost no highlight; the window keeps -- and is boosted past -- the shine the whole tower used to have,
//because a window IS the glass on a building and should be the only thing on it mirroring the sky.
float FacadeSmoothness;
float FacadeHighlight;
float WindowHighlightBoost;
float WindowReflectionBoost;

//Albedo of the glass itself: what is behind a pane is a dim room, not a rendered wall.
float3 WindowGlassColor;

//Glass is glass: no dial, and the value that makes FresnelSchlick and the roughness lerp identities, so a
//pane behaves exactly as every polished surface elsewhere in the scene does.
static const float WindowSmoothness = 1.0;

#if OPENGL

//OpenGL ES (#1058): the three below through Noise.fxh's key, which has no integer mix to call (see there). A window's key
//is its cell offset by WINDOW_KEY_STRIDE cells per building id: a whole number a float holds exactly at every id the
//city reaches, and every window of every tower apart while a facade has fewer cells than that along each axis (the
//tallest skyline slab at the 2.2-unit pitch has about seventy). The buzz salt is not the desktop's 0x7fffffff, which a
//float rounds to 2^31 and a key's lane then reads as salt 0; 65521 is still above any slot a window reaches (one every
//four minutes or more: half a year).
static const float WINDOW_KEY_STRIDE = 257.0;
static const float WINDOW_BUZZ_SALT = 65521.0;

float BuildingRoll(float2 buildingId, float salt)
{
    return HashUnit(HashSalt(HashCell(buildingId), salt));
}

HASH WindowSeed(float2 buildingId, float2 cell)
{
    return HashCell(cell + buildingId * WINDOW_KEY_STRIDE);
}

float WindowRoll(HASH seed, float salt)
{
    return HashUnit(HashSalt(seed, salt));
}

#else

//One building's own roll in [0,1) for each salt (#674): an integer hash of its cell, the very mixer (Noise.fxh HashMix) City.FacadeRoll
//runs on the CPU for the facade's kind. Hash21 is a float hash with an exact 50 x 100 period over integer ids - at
//0.37 cells per world unit, 135 x 270 units - so the tone, the neon pick and hue, and the LED strip and its height
//each repeated in the same arrangement six times across the ~840-unit city. buildingId is floor()ed, so the cast is exact.
float BuildingRoll(float2 buildingId, uint salt)
{
    int2 cell = (int2)buildingId;
    return HashUnit(HashMix(asuint(cell.x) * 0x8da6b343u ^ asuint(cell.y) * 0xd8163841u ^ salt * 0xcb1ab31fu));
}

//One window's own seed (#674): its building's cell and its own, mixed as integers, so every window of every tower
//rolls apart. The windows rolled on Hash21(cell + buildingId * 101), and that float hash keeps three bits of
//fraction by buildingId ~100: a far tower had about nine distinct rhythms among four hundred windows and a fifth of
//its rows the same as another. Its warm or cool lamp rolled on the cell alone, so every tower in the city wore one
//layout of warm and cool panes. Both ids are floor()ed, so the casts are exact; a cell in the wall margin is -1.
uint WindowSeed(float2 buildingId, float2 cell)
{
    int2 b = (int2)buildingId;
    int2 c = (int2)cell;
    return HashMix(HashMix(asuint(b.x) * 0x8da6b343u ^ asuint(b.y) * 0xd8163841u) ^ asuint(c.x) * 0x9e3779b1u ^ asuint(c.y) * 0x85ebca77u);
}

//A window's roll in [0,1) for a salt: the lit state of each of its slots takes the slot's index, and the neon buzz
//WINDOW_BUZZ_SALT, above any slot a window reaches (the index grows by one a hold of four minutes or more). The rolls
//that need few bits - the rhythm, the restlessness, the lamp and the neon contrast - are cut from the seed's own bits
//instead, since the seed is already a finished hash. A mix for each of them cost 0.11 ms on a screen of far facades
//(Testbed, 3840 x 1600 at ssaa 2, four alternating pairs); cut from the seed, 0.02 in the day city and nothing in the neon.
static const uint WINDOW_BUZZ_SALT = 0x7fffffffu;

float WindowRoll(uint seed, uint salt)
{
    return HashUnit(HashSalt(seed, salt));
}

#endif

//A fully saturated color from a hue in [0,1] - the neon signs' palette. Pure and bright; the brightness
//that makes them bloom comes from CityWindowBrightness, not from here.
float3 HueToRGB(float h)
{
    float3 k = frac(h + float3(0.0, 2.0 / 3.0, 1.0 / 3.0));
    return saturate(abs(k * 6.0 - 3.0) - 1.0);
}

//The render's grain, and it has to be NOISE rather than a sum of waves. The scene's own SurfaceReliefWorld
//summed seven sines along seven fixed 3D directions until #674 - believed to decorrelate over a triplanar floor, and
//the island's flat cap wove exactly as described here, so it is noise too now. A facade is a FLAT, axis-aligned plane, and on one of those only each direction's projection
//into the plane survives. Several of the seven project alike, the sum interferes with itself, and the wall
//comes out under a regular diagonal weave: woven cloth, not plaster. (It is the trap the cannon barrel
//already showed once, one surface further on, and the reason that function has seven octaves in the first
//place -- on a plane no number of them is enough.) A hashed lattice has no preferred direction to interfere
//along, so it cannot weave however few octaves it is given.
//Returns the value AND both partial derivatives, in the units of p. Analytic rather than taken with
//ddx/ddy, and that buys two things: the tilt below needs no tangent frame reconstructed from screen
//derivatives, and with no gradient op left anywhere in the grain the whole of it can sit behind a branch on
//a uniform -- which is this shader's rule for scene-gated work, and the off switch a low quality preset needs.
float3 FacadeNoise(float2 p)
{
    float2 cell = floor(p);
    float2 f = p - cell;

    //Smoothstep and its own derivative. Not the raw fraction: a linear ramp's derivative jumps at every cell
    //boundary, which would print the noise lattice straight back onto the wall as a grid of creases in the
    //normal -- one regular pattern traded for another.
    float2 u = f * f * (3.0 - 2.0 * f);
    float2 du = 6.0 * f * (1.0 - f);

    float a = Hash21(cell);
    float b = Hash21(cell + float2(1, 0));
    float c = Hash21(cell + float2(0, 1));
    float d = Hash21(cell + float2(1, 1));

    //The bilinear patch written as a + k0.u + k1.v + k2.u.v, which differentiates by inspection
    float k0 = b - a;
    float k1 = c - a;
    float k2 = a - b - c + d;

    //All three scaled alike by the [0,1] -> [-1,1] remap, so the derivatives stay the derivatives OF the value
    return float3(
        (a + k0 * u.x + k1 * u.y + k2 * u.x * u.y) * 2.0 - 1.0,
        (k0 + k2 * u.y) * du.x * 2.0,
        (k1 + k2 * u.x) * du.y * 2.0);
}

//Three octaves of it, value and gradient together. Amplitudes sum to one, so FacadeGrainStrength stays the
//peak height in world units, and each octave fades out on its own once a pixel grows past half its cell --
//the same per-octave band-limiting ReliefOctave does, so the render is fully present on the towers around the
//arena and silently gone on the skyline behind them instead of boiling into a moire.
//
//Three and not more: a fourth would have a cell of some four centimetres of tower, which is inside two units
//of the eye -- closer than the play camera ever gets to a facade -- and it measured at 0.16 ms of the frame.
//Footprint arrives in the same units as the position.
float3 FacadeGrain(float2 position, float footprint)
{
    float3 grain = 0;
    float amplitude = 0.57;
    float frequency = 1.0;

    [unroll]
    for (int i = 0; i < 3; i++)
    {
        float3 octave = FacadeNoise(position * frequency);

        //The gradient is with respect to this octave's own scaled position, so it carries its frequency back
        grain += amplitude * saturate(1 - footprint * frequency * 2.0) * float3(octave.x, octave.yz * frequency);

        amplitude *= 0.5;
        frequency *= 2.17;   //not an exact doubling, which would line successive octaves' lattices up
    }

    return grain;
}

//The profile of one edge of the plaster frame moulding around a pane, as a function of the per-axis cell
//coordinate `withinCell` (0 at the pane centre, 1 at the wall centre between panes). It returns THREE
//things as a float3, each of which the shading below reads separately so the moulding reads as a real
//raised body and not as a painted-on stripe:
//
//   .x = the bead height (0 off the moulding, 1 on its crest). Drives the normal tilt.
//   .y = the bead's analytic slope (signed: +rising up the inner flank toward the glass, -falling down
//        the outer flank toward the wall). Tilts the normal on both flanks so light catches the crest.
//   .z = a sharper "on the crest" mask, near-1 only across the flat top of the bead and 0 on the flanks.
//        This is what gets LIGHTENED -- the crest stands proud, catches the sun, reads as the top face of
//        a real piece of trim, where a height field alone would leave its top the same shade as its sides.
//
//The moulding occupies the ring between the glass edge (withinCell = WindowFill) and its own outer edge
//(WindowFill + WindowFrameWidth). The crest is a real flat top -- a classical profile is a flat fillet, not
//a needle -- occupying the middle third of the ring, with the two flanks rising to and falling from it.
//The flanks are kept SHARP (a fraction of the footprint, not the whole bead width): a moulding that reads
//as standing off the wall has crisp edges, and the first version's mistake was softening the whole bead
//across the footprint, which smeared it into the blurry line you could not read as 3D.
//
//`soft` widens only each flank by the pixel footprint (so a sub-pixel edge still anti-aliases rather than
//shimmering), never the whole bead. At WindowFrameWidth <= 0 this returns 0 (frame off).
float3 WindowFrameProfile(float withinCell, float WindowFill, float WindowFrameWidth, float footprint)
{
    float3 result = 0;

    if (WindowFrameWidth > 0.0)
    {
        float edge0 = WindowFill;
        float edgeOuter = WindowFill + WindowFrameWidth;
        float crest0 = WindowFill + WindowFrameWidth * 0.34;
        float crest1 = WindowFill + WindowFrameWidth * 0.66;

        //The two flanks are each anti-aliased across roughly one pixel -- sharp, but not a shimmering hard
        //step. The flat crest between them is the fillet's own top face.
        float soft = max(footprint * 0.7, WindowFrameWidth * 0.06);
        float inner = smoothstep(edge0 - soft, edge0 + soft, withinCell);
        float outer = 1.0 - smoothstep(edgeOuter - soft, edgeOuter + soft, withinCell);
        float bead = saturate(min(inner, outer));

        //The flat top: 1 between crest0 and crest1, softening off across a pixel at each end of the fillet.
        float topSoft = max(footprint * 0.7, WindowFrameWidth * 0.06);
        float crest = smoothstep(crest0 - topSoft, crest0 + topSoft, withinCell)
            * (1.0 - smoothstep(crest1 - topSoft, crest1 + topSoft, withinCell));

        //The slope is the bead's height derivative: +1 scaled up the inner flank, -1 down the outer, ~0 on
        //the flat crest. Used to tilt the normal; on the crest itself it is ~0, which is correct (a flat
        //top face has the wall's own normal). Analytic so no ddx/ddy is needed in the frame block.
        float innerSlope = 6.0 * inner * (1.0 - inner) / max(2.0 * soft, 1e-5);
        float outerSlope = 6.0 * outer * (1.0 - outer) / max(2.0 * soft, 1e-5);
        float slope = innerSlope - outerSlope;

        result = float3(bead, slope, crest);
    }

    return result;
}

//How much of a pixel the interval [a, b] covers, the pixel spanning `footprint` about x: a box filter, not a
//smoothstep. A smoothstep across a feature narrower than the pixel still peaks at a half, so a glazing bar a
//tenth of a pixel wide would draw as a half-bright line; the box filter gives it its tenth, which is what keeps
//the window surround's pieces reading at their true weight on the far towers instead of shimmering or vanishing.
float WindowSpan(float x, float a, float b, float footprint)
{
    return saturate((min(x + 0.5 * footprint, b) - max(x - 0.5 * footprint, a)) / max(footprint, 1e-4));
}

//The city needs each building's own extent, not just world position, so windows can be laid out relative to
//the tower (a consistent edge margin) instead of on a world grid that clips them at the corners. This VS
//hands the pixel shader the offset from the building's centre and the building's world size. The box is the
//1x1x1 unit cube, so a transformed unit direction is the world size along that axis and the transform of the
//object origin is the centre; Bone is applied exactly as for the position. Everything else matches MainVS.
struct CityVSOutput
{
    float4 Position : SV_POSITION;
    float3 WorldPosition : TEXCOORD0;
    float3 WorldNormal : TEXCOORD1;
    //The instance's custom vector, which the city uses for itself (City.cs, #678): x is the tower's facade-kind roll,
    //y is 1 on a cornice, zw the tower's anchor (#1066). The city has no neighbour occlusion, so CityPS hands the
    //lighting the no-occlusion vector.
    float4 Style : TEXCOORD2;
    float3 PosFromCenter : TEXCOORD3;
    float3 BuildingSize : TEXCOORD4;
};

CityVSOutput CityVS(VertexShaderInput input, InstanceInput instance)
{
    CityVSOutput output;

    float4x4 world = float4x4(instance.WorldRow1, instance.WorldRow2, instance.WorldRow3, instance.WorldRow4);
    float4 worldPosition = mul(mul(input.Position, Bone), world);

    output.WorldPosition = worldPosition.xyz;
    output.Position = mul(mul(worldPosition, View), Projection);
    output.WorldNormal = NormalToWorld(input.Normal, world);
    output.Style = instance.Custom;

    float3 center = mul(mul(float4(0, 0, 0, 1), Bone), world).xyz;
    output.PosFromCenter = worldPosition.xyz - center;
    output.BuildingSize = float3(
        length(mul(mul(float4(1, 0, 0, 0), Bone), world).xyz),
        length(mul(mul(float4(0, 1, 0, 0), Bone), world).xyz),
        length(mul(mul(float4(0, 0, 1, 0), Bone), world).xyz));

    return output;
}

//THE NEON CITY'S LED STRIP (#1369): a thin line of the tower's contrast colour along one floor's slab edge, in the
//spandrel between two window rows, the way real towers carry a light strip round a floor. It replaced a solid band
//about a window pitch tall that lay across a row of windows and part of the next, panes and wall alike, which the owner
//could not read as anything. A third of the towers carry one, near a hashed absolute height (so a tower's tiers carry it
//at about one height), snapped to the nearest edge between two of this box's window rows and never in its wall margin;
//a box that has no such edge near the height carries none. NEON_STRIP_HALF world units each side of the edge, never more
//than 0.8 of the spandrel's half so it never reaches the glass, and box-filtered across the pixel (the overlap of the
//pixel's extent with the strip), so a far strip dims to its share of the pixel instead of shimmering.
static const float NEON_STRIP_HALF = 0.09;

float NeonStrip(float2 buildingId, float gridY, float countY, float cellPitchY, float footprintY, float fillY,
    float worldY, float posFromCenterY, float interiorY, float vertical)
{
    float hasStrip = step(0.67, BuildingRoll(buildingId, 4u));
    float stripHeight = 5.0 + BuildingRoll(buildingId, 5u) * 34.0;

    //The edge between two rows nearest that height, in this box's grid (row edges are the integers of gridY)
    float boxCentreY = worldY - posFromCenterY;
    float edge = floor((stripHeight - boxCentreY + interiorY) / cellPitchY + 0.5);
    float between = step(1.0, edge) * step(edge, countY - 1.0);

    //Half the strip in cells, kept to 0.8 of the spandrel's half (withinCell's fill is in half cells)
    float stripHalf = min(NEON_STRIP_HALF / cellPitchY, 0.8 * (1.0 - fillY) * 0.5);
    float d = abs(gridY - edge);
    float p = max(footprintY, 1e-4);
    float cover = saturate((min(d + p * 0.5, stripHalf) - max(d - p * 0.5, -stripHalf)) / p);

    return hasStrip * between * vertical * cover;
}

//What the window reflections (#1065, CityReflection.fxh) need of a facade pixel CityShade has shaded:
//the face's own normal, how much of the pixel is glass, the cavity the lighting took, and the pixel's extent across
//the facade in world units. CityPS throws it away, and the compiler with it.
struct CityReflectInputs
{
    float3 Normal;
    float Glass;
    float Cavity;
    float Footprint;
    float Kind;
};

float4 CityShade(CityVSOutput input, out CityReflectInputs reflectInputs)
{
    float3 worldNormal = normalize(input.WorldNormal);

    //Which pair of world axes runs across this facade. Branchless: a lerp on the face's own normal,
    //which is constant over a flat face, so the derivatives below stay well defined.
    float facingX = step(abs(worldNormal.z), abs(worldNormal.x));
    //Facade coordinates measured from the building centre (horizontal axis picked by the facing), and the
    //building's half-size along the same two axes. Vertical is always world Y.
    float2 posFromCenter = float2(lerp(input.PosFromCenter.x, input.PosFromCenter.z, facingX), input.PosFromCenter.y);
    float2 halfSize = float2(lerp(input.BuildingSize.x, input.BuildingSize.z, facingX), input.BuildingSize.y) * 0.5;

    //Roofs and the ground faces get no windows
    float vertical = 1 - step(0.5, abs(worldNormal.y));

    //The building this facade belongs to: the tower's anchor, which every box of it carries in Style.zw (City.cs), so
    //it is one value across the whole tower (neon hue per tower, and a window pattern that belongs to the building
    //not the world grid). A box's own centre was it until #1066: an L's wing, a podium's tower and a leaning tier
    //stand off the tower's centre and would each have been a building of another tone.
    float2 buildingId = floor(input.Style.zw * 0.37);

    //ITS KIND OF FACADE (#678's second step). Every tower wore the same punched windows, so the city was one
    //building ~1800 times over; the #671 audit's references draw a downtown of kinds. Half keep the punched wall
    //the config authors; the rest are a GLASS CURTAIN WALL (windows filling the cell, a thin mullion between),
    //RIBBON WINDOWS (a continuous band of glass along every floor) or PIERS (tall narrow windows between deep
    //vertical fins). The kind is the tower's, so it holds across all its faces and tiers; everything below reads
    //`fill` and `pitch` where it read the config's figures, so the frames, sills, reveals, lit share and the
    //distance fade all follow the kind with no second path. The roll is the generator's (City.cs's FacadeRoll, an
    //integer hash, carried in the instance's Style.x), so the cornice it crowns the stone towers with and the windows
    //under it are one decision by construction. (Rolled here first, with a copy in the generator for the cornices; the
    //two agreed when checked, but only as long as both were kept in step.)
    float facadeKind = input.Style.x;
    float2 fill = float2(WindowFillX, WindowFillY);
    float2 pitch = float2(WindowPitchX, WindowPitchY);
    fill = facadeKind < 0.5 ? fill : (facadeKind < 0.68 ? float2(0.9, 0.84) : (facadeKind < 0.84 ? float2(0.97, 0.5) : float2(0.34, 0.88)));
    pitch.x *= facadeKind < 0.5 ? 1.0 : (facadeKind < 0.68 ? 0.85 : (facadeKind < 0.84 ? 1.0 : 0.8));

    //Windows laid out relative to the building rather than on a world grid: a fixed wall margin (WindowMargin) is held
    //at every edge and the windows are spread evenly across the interior, so none is jammed into a corner and every
    //tower carries the same border. The count is solved from the building's world size against the target pitch, so a
    //taller tower still gets more floors and a wider one more columns: the interior left for glass after the margin, the
    //whole windows that fit at the target pitch, and the per-building pitch that fills the interior evenly (kept near the
    //target, so it still reads natural).
    float2 interior = halfSize - WindowMargin;
    float2 count = floor(interior * 2.0 / pitch + 0.5);
    float hasGrid = step(1.0, count.x) * step(1.0, count.y) * vertical;
    float2 cellPitch = (interior * 2.0) / max(count, 1.0);

    float2 grid = (posFromCenter + interior) / cellPitch;
    float2 cell = floor(grid);
    float2 withinCell = abs(frac(grid) - 0.5) * 2;

    //The pixel's extent across the facade, per axis, in cells. Band-limited the way every other feature
    //here is: once a pixel covers more than a window the pattern fades to its own average rather than
    //aliasing into a moire of lit and unlit floors, which is what a city at distance would otherwise do.
    float2 footprint = (abs(ddx(posFromCenter)) + abs(ddy(posFromCenter))) / cellPitch;
    float resolvable = saturate(1 - max(footprint.x, footprint.y));

    float2 shape = smoothstep(fill + footprint, fill - footprint, withinCell);

    //No glass in the wall margin outside the interior (the cut lands in wall, so it needs no smoothing)
    float2 inside = step(abs(posFromCenter), interior);
    float window = shape.x * shape.y * hasGrid * inside.x * inside.y;

    float facadeY = input.WorldPosition.y;
    HASH windowSeed = WindowSeed(buildingId, cell);

    //A window does not decide once and for all — SOME windows (#619). A restless few keep their own rhythm,
    //minutes of their own length and then a new decision, so now and then a lamp somewhere goes out and
    //another comes on; the rest hold for the whole evening. A city whose windows never change reads as a
    //texture of a city, and one where every window re-rolls every few seconds read as a disco: thousands of
    //windows in view turn one window's calm rhythm into a hundred and fifty changes a second.
    float rhythm = HashBits(windowSeed, 20u, 12u);
    float restless = step(HashBits(windowSeed, 12u, 8u), WindowRestlessFraction);
    float interval = WindowHoldSeconds + rhythm * WindowHoldVariation;
    float slot = restless * CityWindowTime / interval + rhythm * 37.0;
    float slotIndex = floor(slot);

    float wasLit = step(1 - WindowLitFraction, WindowRoll(windowSeed, HASH_SALT(slotIndex)));
    float willBeLit = step(1 - WindowLitFraction, WindowRoll(windowSeed, HASH_SALT(slotIndex) + 1u));

    //The switch is a short fade rather than a cut: at this distance a lamp that vanishes between two
    //frames reads as a rendering glitch, one that dies over a moment reads as somebody leaving. Seconds,
    //turned into this window's share of its interval; a settled window never fades, whatever its phase.
    float fade = WindowSwitchSeconds / interval;
    float lit = lerp(wasLit, willBeLit, restless * smoothstep(1 - fade, 1, frac(slot)));

    //Ordinary warm/cool lamp for the plain daytime city
    float3 lamp = lerp(WindowWarm, WindowCool, step(0.5, HashBits(windowSeed, 11u, 1u)));

    //Fading to the average keeps a distant tower a dim glowing block instead of a flickering one
    float coverage = lerp(fill.x * fill.y * WindowLitFraction * hasGrid * inside.x * inside.y, window * lit, resolvable);

    //Where the facade is glass rather than plaster, which is what the material below is blended by. NOT the
    //emission's coverage: that one is multiplied by `lit`, and whether the lamp behind a pane happens to be
    //on says nothing about what the pane is made of -- a dark window is still the one part of the wall that
    //mirrors the sky. Faded to the windows' own area fraction at distance, the same band-limiting the
    //emission gets, so a far tower becomes one averaged material instead of aliasing between two.
    float glass = lerp(fill.x * fill.y * hasGrid * inside.x * inside.y, window, resolvable);

    //--- The surround, the sill, the reveal and the glazing bars (#435) ------------------------------------------
    //The moulding below was already here and was right in shape, and it still could not be seen: it was a tenth of
    //a half-cell wide, about 0.085 world units, which is one pixel at 60 units at 1600x900 and nothing past it, and
    //`resolvable` then switched it off entirely wherever a pixel covered more than a window. What the references
    //show a window reading by at a tower's distance is not a moulding's relief but four flat, box-filtered cues
    //that survive being small: the surround's own tone, the sill's lit top over its shadow, the reveal's shadow on
    //the glass, and the bars across the pane. Measured in withinCell's half-cell units, so every width is divided
    //by the half-cell it runs across; the footprint is doubled for the same reason (it is in whole cells).
    float2 halfCell = cellPitch * 0.5;
    float2 cellFootprint = max(footprint * 2.0, 1e-4);
    float signedCellY = (frac(grid.y) - 0.5) * 2.0;
    float windowGate = hasGrid * inside.x * inside.y * vertical;

    float paneSpan = WindowSpan(withinCell.x, -fill.x, fill.x, cellFootprint.x)
        * WindowSpan(signedCellY, -fill.y, fill.y, cellFootprint.y);
    float surroundX = fill.x + WindowFrameWidth;
    float surroundY = fill.y + WindowFrameWidth;
    float surround = saturate(WindowSpan(withinCell.x, -surroundX, surroundX, cellFootprint.x)
        * WindowSpan(signedCellY, -surroundY, surroundY, cellFootprint.y) - paneSpan) * windowGate;

    float sillHalfX = surroundX + WindowSillOverhang / halfCell.x;
    float sillTop = -surroundY;
    float sillBottom = sillTop - WindowSillHeight / halfCell.y;
    float sillAcross = WindowSpan(withinCell.x, -sillHalfX, sillHalfX, cellFootprint.x);
    float sill = sillAcross * WindowSpan(signedCellY, sillBottom, sillTop, cellFootprint.y) * windowGate;
    float sillShade = sillAcross * WindowSpan(signedCellY, sillBottom - WindowSillShadow / halfCell.y, sillBottom, cellFootprint.y) * windowGate;

    float reveal = WindowSpan(withinCell.x, -fill.x, fill.x, cellFootprint.x)
        * WindowSpan(signedCellY, fill.y - WindowRevealDepth / halfCell.y, fill.y, cellFootprint.y) * windowGate;

    //One upright down the middle and one rail a third of the way up, the way a sash window is divided
    float barHalfX = 0.5 * WindowBarWidth / halfCell.x;
    float barHalfY = 0.5 * WindowBarWidth / halfCell.y;
    float railY = fill.y * 0.33;
    float bars = saturate(WindowSpan(withinCell.x, -barHalfX, barHalfX, cellFootprint.x)
        + WindowSpan(signedCellY, railY - barHalfY, railY + barHalfY, cellFootprint.y)) * paneSpan * windowGate;

    glass *= 1.0 - bars;
    coverage *= (1.0 - bars) * (1.0 - 0.5 * reveal);

    //The plaster frame moulding around each pane. Two earlier versions were wrong in instructive ways: the
    //first combined the two axes with max and drew a grid over the facade; the second was a correct ring but
    //a height field at 0.015 world units, softened across the whole footprint, which read as a blurry line
    //rather than as trim standing off the wall. A moulding that reads as 3D needs three things a flat bead
    //lacks: a CRISP edge (so the eye sees a body, not a gradient), a LIT FLAT TOP that stands proud of the
    //wall and catches the sun, and a CAST SHADOW thrown onto the wall in the sun's lee. All three are below.
    //
    //WindowFrameProfile returns (.x height, .y slope, .z crestTop): the height tilts the normal, the crest
    //mask picks out the flat fillet's top to be lightened, and the slope carries the flank shading. The two
    //axes are gated by each other's pane span so the four pieces meet as one ring per window, never a grid.
    float3 frameX = WindowFrameProfile(withinCell.x, fill.x, WindowFrameWidth, footprint.x);
    float3 frameY = WindowFrameProfile(withinCell.y, fill.y, WindowFrameWidth, footprint.y);

    //The cross-axis span of one window plus its frame: 1 inside, softening to 0 across one pixel at the
    //pane's outer edge, so the bead stops where the wall between windows begins.
    float paneSpanX = 1.0 - smoothstep(fill.x + WindowFrameWidth - footprint.x, fill.x + WindowFrameWidth + footprint.x, withinCell.x);
    float paneSpanY = 1.0 - smoothstep(fill.y + WindowFrameWidth - footprint.y, fill.y + WindowFrameWidth + footprint.y, withinCell.y);

    //Side beads (height/slope/crest on X) exist only within the pane's vertical span; head/sill (on Y) only
    //within its horizontal span. The two never run past the pane, so they form a ring, not a grid.
    float frameBead = saturate(max(frameX.x * paneSpanY, frameY.x * paneSpanX)) * (1.0 - glass) * hasGrid * inside.x * inside.y * vertical;
    float frameCrest = saturate(max(frameX.z * paneSpanY, frameY.z * paneSpanX)) * (1.0 - glass) * hasGrid * inside.x * inside.y * vertical;
    frameBead = lerp(0.0, frameBead, resolvable);
    frameCrest = lerp(0.0, frameCrest, resolvable);

    //The cast shadow: the moulding stands proud of the wall, so it occludes the sun for the strip of wall on
    //its lee side. Sample the bead mask a little way DOWN-SUN from this pixel and, if that offset point sits
    //on the frame, this pixel is in the frame's shadow. The offset is the frame's own height projected onto
    //the wall along the sun's direction -- the same geometry a real projection-cast shadow uses, and the one
    //cue that most strongly reads as "this trim is raised", because a flat stripe casts nothing. `cellPitch`
    //turns the world-space offset back into the cell space `withinCell` lives in. Softened by the footprint
    //so the penumbra widens at distance instead of aliasing; zero where the sun is behind the camera (no
    //visible cast shadow then, and the division would blow up).
    float2 sunOnFacade = float2(lerp(SunDirection.x, SunDirection.z, facingX), SunDirection.y);
    float sunLen = length(sunOnFacade);
    float frameShadow = 0.0;
    if (sunLen > 0.05)
    {
        float2 offsetDir = sunOnFacade / sunLen;
        //Project the bead's height along the sun direction: taller trim throws a longer shadow.
        float2 offsetCells = offsetDir * WindowFrameHeight * 1.7 / cellPitch;
        float3 ssX = WindowFrameProfile(withinCell.x - offsetCells.x, fill.x, WindowFrameWidth, footprint.x);
        float3 ssY = WindowFrameProfile(withinCell.y - offsetCells.y, fill.y, WindowFrameWidth, footprint.y);
        float shadowBead = saturate(max(ssX.x * paneSpanY, ssY.x * paneSpanX)) * (1.0 - glass) * hasGrid * inside.x * inside.y * vertical;
        //Only the wall in the moulding's lee is shadowed, not the moulding itself, and not the glass.
        shadowBead *= (1.0 - frameBead) * (1.0 - glass);
        float penumbra = max(footprint.x, footprint.y);
        frameShadow = lerp(shadowBead, 0.0, saturate(penumbra * 3.0)) * resolvable;
    }

    float3 lampColor = lamp;
    float windowFlicker = 1.0;
    float3 signEmission = float3(0.0, 0.0, 0.0);

    //One tower is not the next. Real renders are mixed and painted and weathered per building, and once the
    //wall is matte its tone is the only variety it has left -- the tonal spread the skyline used to get came
    //from the mirror, and goes out with it. Off the building's own id, so it is one shade per tower.
    float3 facadeColor = FacadeColor * (1.0 + FacadeColorVariation * (BuildingRoll(buildingId, 1u) - 0.5) * 2.0);

    //Neon night city, gated at runtime by CityNeon; both the Testbed and the map editor drive it (V cycles
    //to the neon scene in the editor too). The skyline runs on magenta and cyan, the pink-and-blue of a neon
    //street, with the odd off-colour tower; about one window in six sparks the opposite hue, a thin LED strip runs
    //along one floor's slab edge on some towers in the contrast colour (NeonStrip, #1369), and a fraction of it all
    //buzzes. Brightness sits over the glare threshold, so every lit pane blooms.
    //
    //A uniform branch, deliberately: CityNeon is 0 in the ordinary city — the DEFAULT scene — and this block
    //is ~7 hashes of per-pixel work that the lerps below would throw away entirely at 0. A branch on a
    //uniform is non-divergent (every pixel takes the same path) and there are no gradient ops inside, so it
    //is derivative-safe; the defaults above already hold the plain-city values for the else path.
    [branch]
    if (CityNeon > 0.0)
    {
        float3 neonMagenta = float3(1.0, 0.04, 0.85);
        float3 neonCyan = float3(0.05, 0.85, 1.0);

        float pickBuilding = BuildingRoll(buildingId, 2u);
        float3 buildingNeon = pickBuilding < 0.45 ? neonMagenta : (pickBuilding < 0.9 ? neonCyan : HueToRGB(BuildingRoll(buildingId, 3u)));
        float3 contrast = buildingNeon.r > buildingNeon.b ? neonCyan : neonMagenta;
        float3 neonWindow = lerp(buildingNeon, contrast, step(0.83, HashBits(windowSeed, 3u, 8u)));

        //The LED strip along a floor's slab edge on some towers, in the contrast colour (#1369)
        float strip = NeonStrip(buildingId, grid.y, count.y, cellPitch.y, footprint.y, fill.y, facadeY, posFromCenter.y,
            interior.y, vertical);

        //A fraction of the windows buzz on and off, the way a tired neon tube does
        float flickerId = WindowRoll(windowSeed, WINDOW_BUZZ_SALT);
        float buzz = 0.55 + 0.45 * step(0.45, frac(CityWindowTime * (5.0 + flickerId * 9.0) + flickerId * 13.0));

        //Kept as lerps by CityNeon (not straight assignments), so a fractional CityNeon still blends exactly
        //as it did when this ran unconditionally
        lampColor = lerp(lamp, neonWindow, CityNeon);
        windowFlicker = lerp(1.0, lerp(1.0, buzz, step(1.0 - WindowBuzzFraction, flickerId)), CityNeon);
        signEmission = strip * contrast * (CityWindowBrightness * 1.6) * CityNeon;
        facadeColor = lerp(facadeColor, FacadeNeonColor, CityNeon);
    }

    //The render's grain, in the facade's own 2D frame. Offset by the building's id so every tower is rendered
    //in its own patch rather than all of them wearing one pattern at the same height, and by the facing so a
    //tower's two axes do not match each other. Anchored to the building, like the window grid and for the same
    //reason; the pattern does not carry around a corner, which a hard 90-degree edge hides.
    //
    //The footprint is the window grid's own, multiplied back out of cells into world units along the facade --
    //that quantity is already abs(ddx) + abs(ddy) of posFromCenter, so reusing it saves a second pair of
    //derivative ops rather than merely tidying.
    float2 facadeFootprint = footprint * cellPitch;

    //Vertical faces only. A roof's posFromCenter is (z, a constant), so the field would degenerate into
    //stripes along one axis there; a flat concrete roof reading flat is the better answer, and it is matte
    //either way, since the material below does not depend on the grain.
    float3 grain = 0;

    //A branch on a uniform, which is what this shader's conventions ask for: FacadeGrainStrength is the one
    //dial that turns the render's grain off, everything below is multiplied away at 0, every pixel takes the
    //same path, and there is not a single gradient op inside -- the noise's gradient being analytic is exactly
    //what makes that last part true.
    [branch]
    if (FacadeGrainStrength > 0.0)
        grain = FacadeGrain((posFromCenter + buildingId * 37.0 + facingX * 19.0) * FacadeGrainFrequency,
            max(facadeFootprint.x, facadeFootprint.y) * FacadeGrainFrequency) * vertical;

    //A facade is an axis-aligned plane, and that is worth exploiting rather than working around: its two
    //tangents ARE world axes, so the height field's analytic gradient becomes a world-space tilt directly --
    //no tangent frame rebuilt from screen derivatives, no ddx of the height, and exact. The same flatness that
    //makes a sum of sines weave here is what makes this cheap.
    float3 tangentAcross = facingX > 0.5 ? float3(0, 0, 1) : float3(1, 0, 0);
    float3 slope = FacadeGrainStrength * FacadeGrainFrequency * (grain.y * tangentAcross + grain.z * float3(0, 1, 0));

    //The frame's own tilt rides the same mechanism: its analytic slope (frameX.y / frameY.y) becomes a
    //world-space lean on the bead's two flanks. The slope is gated by the bead mask, so it is exactly zero
    //over the glass and in the deep wall -- only the bead's two rising/falling edges tilt the normal, which
    //is what makes the moulding read as standing proud of the wall rather than as a painted-on stripe.
    //Scale by the bead height (world units) the way the grain's slope carries FacadeGrainStrength.
    slope += WindowFrameHeight * frameBead * (frameX.y * tangentAcross + frameY.y * float3(0, 1, 0));

    //Tilted first and blended back towards the flat face by the glass mask, never the other way round: a pane
    //is flat, but folding the mask into the height would put a window edge inside the gradient.
    float3 shadingNormal = normalize(worldNormal - slope * (1.0 - glass));
    float grainField = grain.x;

    //A tilted normal alone is not enough, and that is the lesson the ground's coursed slabs already taught:
    //relief by normal has its bumps lit and its hollows just as bright as its peaks, which is most of why it
    //reads as a painted-on texture rather than as shape. At a tower's distance a few degrees of tilt changes
    //a matte surface's N.L by a percent or two and is simply invisible. So the same field also SHADES -- it
    //darkens the ambient a hollow cannot see, and mottles the render's own tone, which at this range is the
    //stronger cue of the two. One field doing both is what a real render does: the hollows hold the shade and
    //the high spots wear lighter. Off over the glass, which is flat and evenly tinted.
    float plaster = 1.0 - glass;
    float cavity = 1.0 - FacadeGrainShading * saturate(-grainField) * plaster;

    facadeColor *= 1.0 + FacadeGrainShading * grainField * plaster;

    //The frame's three shading cues, each strong enough to read at a tower's distance:
    //  - the FLAT TOP lightens, because a fillet standing proud catches the sky and the sun a flat wall does
    //    not. This is the cue that says "the top of a body", and it is why the profile keeps a crest mask
    //    separate from the height: lightening the whole bead would light its shadowed flanks too.
    //  - the CAST SHADOW darkens the wall in the moulding's lee (frameShadow, computed above). This is the
    //    cue that says "a body that occludes the sun", and a flat stripe casts none -- which is exactly why
    //    the height-field-only version read as paint.
    //  - the cavity term still darkens the bead's own hollows for the grain, untouched by the frame.
    facadeColor *= 1.0 + WindowFrameShading * 1.4 * frameCrest;
    facadeColor *= 1.0 - WindowFrameShading * 0.9 * frameShadow;
    cavity = saturate(cavity - WindowFrameShading * 0.5 * frameShadow);

    //The surround, the bars and the sill in the frame's own tone; the sill's top faces the sky, so it is lighter
    //again, and the wall under it is in its shadow (#435, see the block where the masks are made)
    facadeColor *= lerp(1.0, WindowFrameTone, saturate(surround + sill + bars));
    facadeColor *= 1.0 + 0.35 * sill;
    facadeColor *= 1.0 - WindowSillShading * sillShade;
    cavity = saturate(cavity - 0.5 * WindowSillShading * sillShade);

    //And the glass gets its own albedo, which is DARK: what is behind a pane is a dim room, not a rendered
    //wall. That is the other half of why the windows read as glass and the wall does not -- a dark surface
    //under a bright mirror is exactly what glass looks like, and it is the same combination that was wrong
    //on the plaster. It also gives a facade its variation back: a pane is dark where it faces nothing and
    //bright where it catches the sky, which is how a glazed tower reads at all.
    facadeColor = lerp(facadeColor, WindowGlassColor, glass);

    //The recessed glass lies in the reveal's shadow along its head
    facadeColor *= 1.0 - 0.45 * reveal * glass;

    //THE CORNICE'S MOULDING (#678's third step). A cornice is the wall's own stone facing the wall's own way, so
    //drawn as wall it vanished into the blank band every tower keeps under its roof (WindowMargin) and read only
    //where the sun happened to throw its shadow down the wall. A moulded cornice reads by its PROFILE: a lit crown
    //where the lip turns up to the sky, a pale fascia, and the dark cove under the overhang that sees no sky. Painted
    //across the slab's own height on its sides (City.cs flags the slab in Style.y; its top is a roof edge), and
    //faded to its own mean of 1 once a pixel spans a third of a unit, the rule every feature here is held to.
    float along = saturate(input.PosFromCenter.y / max(halfSize.y, 1e-3) * 0.5 + 0.5);   //0 at the underside, 1 on top
    float cove = 1.0 - smoothstep(0.18, 0.42, along);
    float crown = smoothstep(0.78, 0.86, along) * (1.0 - smoothstep(0.94, 1.0, along));
    float moulding = lerp(1.0, 1.18 * (1.0 - 0.6 * cove) + 0.35 * crown, saturate(1.0 - facadeFootprint.y / 0.3));
    facadeColor *= lerp(1.0, moulding, input.Style.y * vertical);

    //Two materials on one triangle, blended per pixel: rough plaster, and the glass of the windows in it.
    SurfaceSpecular surface;
    surface.Highlight = lerp(FacadeHighlight, WindowHighlightBoost, glass);
    surface.Environment = lerp(1.0, WindowReflectionBoost, glass);
    surface.Smoothness = lerp(FacadeSmoothness, WindowSmoothness, glass);

    float4 shaded = ShadePixel(input.WorldPosition, shadingNormal, float4(0, 0, 0, 1), float4(facadeColor, 1), 1, cavity, surface);

    shaded.rgb += coverage * lampColor * CityWindowBrightness * windowFlicker;
    shaded.rgb += signEmission;

    reflectInputs.Normal = worldNormal;
    reflectInputs.Glass = glass * vertical;
    reflectInputs.Cavity = cavity;
    reflectInputs.Footprint = max(facadeFootprint.x, facadeFootprint.y);
    reflectInputs.Kind = facadeKind;

    return shaded;
}

float4 CityPS(CityVSOutput input) : COLOR
{
    CityReflectInputs unused;
    return CityShade(input, unused);
}

technique InstancedCity
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL CityVS();
        PixelShader = compile PS_SHADERMODEL CityPS();
    }
};

//THE FAR SKYLINE'S FACADES (#774): the slabs City.cs stands round the grid past its last block, so a street's view ends
//in a city and not in the sky. Only ever seen from across the whole grid, where a frame, a sill, a glazing bar or the
//render's grain is under a pixel and CityPS has faded it out anyway; what still reads there is kept to the letter - the
//window grid of the tower's kind, its lit share and lamps, the facade's tone per building, the neon's colours and LED
//strips - and nothing else is computed. A program of its own and not a branch in CityPS: that one is occupancy-bound, and
//drawn through it the slabs cost the chapter intro's street swing up to 0.45 ms where the sky had been. Every window here
//is a settled one (CityPS's restless few switch over minutes; nobody watches a pane a kilometre off for that long).
float4 CityFarPS(CityVSOutput input) : COLOR
{
    float3 worldNormal = normalize(input.WorldNormal);
    float facingX = step(abs(worldNormal.z), abs(worldNormal.x));
    float2 posFromCenter = float2(lerp(input.PosFromCenter.x, input.PosFromCenter.z, facingX), input.PosFromCenter.y);
    float2 halfSize = float2(lerp(input.BuildingSize.x, input.BuildingSize.z, facingX), input.BuildingSize.y) * 0.5;
    float vertical = 1 - step(0.5, abs(worldNormal.y));
    float2 buildingId = floor(input.Style.zw * 0.37);

    //The tower's kind of facade, as CityPS reads it
    float facadeKind = input.Style.x;
    float2 fill = float2(WindowFillX, WindowFillY);
    float2 pitch = float2(WindowPitchX, WindowPitchY);
    fill = facadeKind < 0.5 ? fill : (facadeKind < 0.68 ? float2(0.9, 0.84) : (facadeKind < 0.84 ? float2(0.97, 0.5) : float2(0.34, 0.88)));
    pitch.x *= facadeKind < 0.5 ? 1.0 : (facadeKind < 0.68 ? 0.85 : (facadeKind < 0.84 ? 1.0 : 0.8));

    float2 interior = halfSize - WindowMargin;
    float2 count = floor(interior * 2.0 / pitch + 0.5);
    float2 cellPitch = (interior * 2.0) / max(count, 1.0);
    float2 grid = (posFromCenter + interior) / cellPitch;
    float2 cell = floor(grid);
    float2 withinCell = abs(frac(grid) - 0.5) * 2;
    float2 footprint = (abs(ddx(posFromCenter)) + abs(ddy(posFromCenter))) / cellPitch;
    float resolvable = saturate(1 - max(footprint.x, footprint.y));

    float2 inside = step(abs(posFromCenter), interior);
    float gate = step(1.0, count.x) * step(1.0, count.y) * vertical * inside.x * inside.y;
    float2 shape = smoothstep(fill + footprint, fill - footprint, withinCell);
    float window = shape.x * shape.y * gate;

    HASH windowSeed = WindowSeed(buildingId, cell);
    float lit = step(1 - WindowLitFraction, WindowRoll(windowSeed, HASH_SALT(floor(HashBits(windowSeed, 20u, 12u) * 37.0))));
    float3 lampColor = lerp(WindowWarm, WindowCool, step(0.5, HashBits(windowSeed, 11u, 1u)));
    float coverage = lerp(fill.x * fill.y * WindowLitFraction * gate, window * lit, resolvable);
    float glass = lerp(fill.x * fill.y * gate, window, resolvable);

    float3 facadeColor = FacadeColor * (1.0 + FacadeColorVariation * (BuildingRoll(buildingId, 1u) - 0.5) * 2.0);
    float3 signEmission = float3(0.0, 0.0, 0.0);

    //The neon city's colours, as CityPS's own block draws them (no buzz: a tired tube is not seen from here)
    [branch]
    if (CityNeon > 0.0)
    {
        float3 neonMagenta = float3(1.0, 0.04, 0.85);
        float3 neonCyan = float3(0.05, 0.85, 1.0);
        float pickBuilding = BuildingRoll(buildingId, 2u);
        float3 buildingNeon = pickBuilding < 0.45 ? neonMagenta : (pickBuilding < 0.9 ? neonCyan : HueToRGB(BuildingRoll(buildingId, 3u)));
        float3 contrast = buildingNeon.r > buildingNeon.b ? neonCyan : neonMagenta;
        float3 neonWindow = lerp(buildingNeon, contrast, step(0.83, HashBits(windowSeed, 3u, 8u)));

        float strip = NeonStrip(buildingId, grid.y, count.y, cellPitch.y, footprint.y, fill.y, input.WorldPosition.y,
            posFromCenter.y, interior.y, vertical);

        lampColor = lerp(lampColor, neonWindow, CityNeon);
        signEmission = strip * contrast * (CityWindowBrightness * 1.6) * CityNeon;
        facadeColor = lerp(facadeColor, FacadeNeonColor, CityNeon);
    }

    facadeColor = lerp(facadeColor, WindowGlassColor, glass);

    SurfaceSpecular surface;
    surface.Highlight = lerp(FacadeHighlight, WindowHighlightBoost, glass);
    surface.Environment = lerp(1.0, WindowReflectionBoost, glass);
    surface.Smoothness = lerp(FacadeSmoothness, WindowSmoothness, glass);

    float4 shaded = ShadePixel(input.WorldPosition, worldNormal, float4(0, 0, 0, 1), float4(facadeColor, 1), 1, 1, surface);
    shaded.rgb += coverage * lampColor * CityWindowBrightness;
    shaded.rgb += signEmission;
    return shaded;
}

technique InstancedCityFar
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL CityVS();
        PixelShader = compile PS_SHADERMODEL CityFarPS();
    }
};
