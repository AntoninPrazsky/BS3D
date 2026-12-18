//===================================================================================================
//CUT GEM (#308): a brilliant-cut stone. Flat faces that each catch the light separately, hard glints
//where a face turns through the highlight, deep saturated colour in the body.
//
//THE FACETS ARE SHADED, NEVER BUILT, AND THAT IS #271'S RULING RATHER THAN A PREFERENCE. #231 cut the
//crystal trophy's mesh to 24 segments with flat per-facet normals and defended it as reading like
//brues; the owner's word was that the cup is HRANATY and should be PLYNULY BEZ OSTRYCH HRAN, and that
//"the intent of 'crystal sharp' was never to see the sharp edges". At a coarse segment count the
//OUTLINE itself goes polygonal, and NO SHADING FIXES A FACETED RIM. #271 named two ways out and this
//takes the second: keep the smooth surface and put the sharpness entirely into the shading.
//
//So SphereMesh is untouched - the same LOD ladder, the same instances, the same silhouette, no new
//geometry anywhere - and the faceting is a HEIGHT FIELD. That choice is not cosmetic either:
//
//  A pixel shader here CANNOT ROTATE A VECTOR FROM OBJECT SPACE INTO WORLD SPACE. The instance streams
//  carry no tangents and the object-to-world rotation never reaches this stage (PerturbNormalFromHeight
//  exists for exactly that reason). So "snap the object-space normal to the nearest facet and use it"
//  cannot be written: the snapped vector has no way home. What CAN be written is a SCALAR that depends
//  on the object-space direction, handed to PerturbNormalFromHeight, which takes its gradient in SCREEN
//  space and therefore does the object-to-world mapping for free, exactly as the vinyl's moulding and
//  the wool's winding already do.
//
//The scalar is the distance from the ball's surface to the plane of the facet it belongs to. Inside one
//facet that is a smooth function whose gradient points along the facet's own normal, so tilting by it
//drives the shading normal towards that facet - constant over the face, stepping at the boundary, with
//the silhouette left exactly circular.
//
//It is also a figure in the NORMAL rather than in the colour, which is what #305 and #311 established
//between them (see WoolPS's header), and on a sphere it is geometrically honest: a cut sphere really
//would have flat faces at those normals. The trophy's problem was that its profile was not a sphere.
//===================================================================================================

//How finely the object-space direction is quantized, and so how many faces the stone is cut into. Each
//step up adds a shell of lattice directions; 2 is a chunky brilliant, 4 is close to a disco ball.
float GemFacetCount;

//How hard the height field drives the shading normal towards its facet's own. Under about 0.5 the faces
//only bend the light and the stone reads as dimpled; over about 2 they are flat to the pixel and the
//edges between them are as hard as this can make them without touching the mesh.
float GemFacetDepth;

//How deeply the body absorbs its own colour along the view. The one figure the C# side states, because
//it is what decides whether the four dark types stay apart from one another - see the note in the
//constant that carries it.
float GemAbsorption;

//The three axes the direction is quantized against. Orthonormal by construction and deliberately not
//aligned to the sphere's own poles, so the cut never agrees with the mesh's seams or with the LOD
//ladder's coarsest rings.
static const float3 GemAxisA = float3(0.8017837, 0.2672612, 0.5345225);
static const float3 GemAxisB = float3(-0.3812464, 0.9174414, 0.1131828);
static const float3 GemAxisC = float3(-0.4605661, -0.2955083, 0.8368858);

//The girdle: how brightly the rim piles light up where a real stone's total internal reflection does,
//and how tightly. Bright and narrow - it is the one thing that says CUT rather than merely shiny.
static const float GemGirdle = 0.9;
static const float GemGirdlePower = 4.0;

//A facet is polished glass, so its highlight is a pinpoint. Tighter even than the marble's, because a
//facet is optically flat where a ground stone surface is merely smooth.
static const float GemGloss = 260.0;
static const float GemGlossStrength = 1.4;

//How much of the environment a facet mirrors, and the floor under the absorbed body so the darkest types
//do not converge on black. THE FLOOR IS NOT A NICETY: absorption tuned for the bright hues takes Type8,
//Type10, Type12 and Type13 to the same near-black, which is four of thirteen lost at once.
static const float GemEnvironment = 1.3;
static const float GemBodyFloor = 0.32;

//How far the body and the girdle are pushed towards their own fully saturated hue (#315). The floor
//above stops the dark types converging on BLACK; it cannot stop them converging on the GREY the
//uncoloured mirror leaves, which is what they measured as doing - black, brown and silver within 4.5 to
//7.3 dE of one another where the vinyl's own worst pair is 7.9. This is the other half of that floor,
//and it costs the saturated stones nothing visible: at constant luminance a red stone is already close
//to its own saturated form, and a neutral one IS it.
static const float GemChromaLift = 1.0;

//How much of the mirror a stone gets, as a share of its own luminance (the compressed map TintEmission
//uses). The mirror is uncoloured, so at full strength on every stone it is simply the SAME light added
//to all thirteen - which is why black and silver arrived 4.5 apart despite one being sixty times darker
//than the other in tint. A dark stone is a light trap; it gives back less of what falls on it.
static const float GemEnvironmentFloor = 0.22;

//Where the facets stop being drawn honestly. Quantized normals put HARD EDGES IN SCREEN SPACE where no
//geometric edge exists, and hard shading edges alias; once a pixel spans a facet there is nothing to
//resolve, so the faceting is faded back to the smooth sphere rather than left to boil. Measured against
//the pixel's reach across the BALL, which is what a facet's size is expressed in - and note #258's trap
//here, which is the same shape: its first band-limit measured the wrong quantity and the whole effect
//existed only in the arithmetic.
static const float GemFacetFadeStart = 0.05;
static const float GemFacetFadeEnd = 0.16;

//THE CAVE'S GLOWWORMS IN THE FACETS (#1374). A cut stone glitters with what it mirrors, and in the cavern what there is
//to mirror is the glowworms on the vault, a field of cold cyan points in the dark. Lit only by the shafts and the
//crystals, the gems were evenly bright beads in a cave that sparkles. So a facet holds a worm or does not, rolled per
//FACET (its cell of the gem's own cut, `facet` below), per BALL (which ball it is, its seed) and per coarse cell of the
//direction the eye sees the ball from. A facet that holds one lights a SPARKLE, a small point at a place of its own
//inside the facet, so the point turns with the ball; as it turns, other faces come to mirror the vault, which alone holds
//worms (high in the mirrored sky, per pixel and smooth), and as the eye moves round the ball its cell changes and the
//worms are rolled again.
//⚠ NOTHING THE ROLL IS KEYED ON MAY CHANGE ACROSS A FACET. At the play size the facets have faded out of the normal
//(GemFacetFadeStart) and the mirror turns smoothly across the ball, so a cell of the MIRRORED direction is a sliver of a
//few pixels: rolled per such cell alone it drew a dust of cyan dashes over every ball, and rolled per facet and such a cell
//(#1384's first sparkle) a point lit only where its own sliver lay and fell in pieces along the cells' straight edges (a
//median of 2 pixels lit on the palette row, against 5 since). The facet's cell is in object space and does not fade;
//the view's cell is taken from the ball's centre, so it is one over the whole ball.
//⚠ The first build lit the WHOLE facet, uniform and hard-edged: the cut is a cube lattice, so a facet is near square, and
//on a pale stone the light tonemaps near white. The owner read it as a white square lamp on the ceiling, which the cave
//does not have, never as glowworms (#1384): a point light mirrored in a flat face is a point.
//GemGlowworms is how bright a worm is (CavernLightingConfig.GemGlowworms; its sparkle shows it GemSparkleGain times
//over), 0 (skipped behind its [branch]) in every other scene; GemGlowwormColour the worms' own colour (CavernAirConfig.GlowwormColor).
float GemGlowworms;
float3 GemGlowwormColour;

//Cells of the direction the ball is seen from, a unit (coarse: the eye goes round a ball through a few as the camera
//orbits), the share of facets that hold a worm in each, and the mirrored height where the vault's worms begin
static const float GemGlowwormTurn = 3.0;
static const float GemGlowwormShare = 0.10;
static const float GemGlowwormLow = 0.35;
//How much of a lit facet's light is the stone's own colour (the worm's light carried through it) against the worm's cyan
static const float GemGlowwormFire = 0.75;
//The sparkle (#1384): its radius in pixels, so a near ball shows a point and not a disc; held under a share of the ball's
//radius, which binds on a ball under about 25 pixels in radius, so a far ball's point stays inside its facet rather than
//covering it (the cut of GEM_FACET_COUNT 2 has facets of three sizes, their inscribed radii 0.063 of the ball's for the
//twelve narrowest, 0.108 and 0.21); how far its place wanders from the facet's centre on each axis, in the same units,
//so it stays inside the narrowest; and how much brighter its core is than a whole facet was, since a point is a small
//share of a face's area
static const float GemSparklePixels = 1.5;
static const float GemSparkleMax = 0.06;
static const float GemSparkleSpread = 0.03;
static const float GemSparkleGain = 4.0;

//The gem's whole shading, with the colour cue's switch (#737) passed as a literal, as PatternShade takes it:
//GemPS below compiles to what it was before the cue existed.
float4 GemShade(PatternVertexShaderOutput input, bool motifCue, ColourCuePaint cue)
{
    float radius = max(length(input.ObjectPosition), 1e-5);
    float3 direction = input.ObjectPosition / radius;

    //Contract point 1.
    float dissolveNoise = DissolveNoise(floor(input.Position.xy / DissolvePixelSize));
    clip(input.Dissolve >= 0 ? dissolveNoise - input.Dissolve : -input.Dissolve - dissolveNoise);

    float footprint = (length(ddx(input.WorldPosition)) + length(ddy(input.WorldPosition))) / radius;

    //Which face this pixel is on: the direction quantized in the gem's own basis (contract point 6 - the
    //cut is object space, so the facets turn with the ball and a rolling stone flashes face after face
    //through the highlight, which IS the style).
    float3 local = float3(dot(direction, GemAxisA), dot(direction, GemAxisB), dot(direction, GemAxisC));
    float3 facet = normalize(round(local * GemFacetCount) / max(GemFacetCount, 1e-3));

    //...and the scalar that carries it into world space for free: how far this point of the surface lies
    //from the plane of its own facet. Smooth within a face, stepping between faces, and its gradient
    //points along the facet normal - see the header for why this cannot be done as a vector.
    float faceted = 1 - smoothstep(GemFacetFadeStart, GemFacetFadeEnd, footprint);
    float height = (dot(local, facet) - 1) * GemFacetDepth * faceted;

    float3 smoothNormal = normalize(input.WorldNormal);
    float3 worldNormal = PerturbNormalFromHeightAtAnySize(smoothNormal, input.WorldPosition, height);

    float3 eyeVector = normalize(EyePosition - input.WorldPosition);
    float3 primary = SrgbToLinear(PatternPrimaryColor);

    //The stone's own colour, saturated at constant luminance (#315). Both the body and the girdle are
    //built off this rather than off the raw tint: the mirror below is uncoloured and swamps whatever
    //chroma a dark tint has, so what little it has must count for more. See SaturateTint - a neutral tint
    //is unmoved by construction, which is what keeps black where it is while brown moves off it.
    //A painted cue (#737) is a second colour band IN the stone, as an agate is banded: the dye takes the tint's place
    //under the facets, which are the normal's and stay over it. SaturateTint is linear in a scale, so a dye that is
    //the plain colour scaled saturates to the plain stone scaled. The mirror's weight below stays the plain colour's.
    float3 dyed = primary;
    if (motifCue) dyed = ColourCueDye(ColourCueMotif(direction, footprint, cue), cue);

    float3 stone = SaturateTint(dyed, GemChromaLift);

    //The body: absorbed along the view, so the stone is deepest where it is thickest and lightens towards
    //the rim where the path through it is short. Floored so the dark types keep their hue instead of all
    //arriving at black together.
    float thickness = saturate(dot(smoothNormal, eyeVector));
    float3 body = max(stone * exp(-GemAbsorption * thickness), stone * GemBodyFloor);

    //A facet is polished glass: barely any broad highlight, a strong mirror, and full smoothness so
    //Fresnel still runs to a mirror at the edge. The mirror is scaled by the stone's own luminance
    //(#315): uncoloured light added equally to all thirteen is light that tells none of them apart, and
    //it was most of why the darkest four measured as one grey.
    SurfaceSpecular surface;
    surface.Highlight = 0.25;
    surface.Environment = GemEnvironment
        * lerp(GemEnvironmentFloor, 1.0, sqrt(saturate(dot(primary, float3(0.2126, 0.7152, 0.0722)))));
    surface.Smoothness = 1;

    float4 shaded = ShadePixel(input.WorldPosition, worldNormal, input.OcclusionData, float4(body, 1), 1, 1, surface);

    float occlusion = SurfaceOcclusion(input.WorldPosition, worldNormal, input.OcclusionData);

    //The glint: a pinpoint off the key light, on the FACET's normal, so it snaps from face to face as the
    //stone turns rather than sliding over it. That snapping is the whole read of a cut stone in motion.
    float3 towardsKey = normalize(KeyLightPosition - input.WorldPosition);
    float3 halfway = normalize(towardsKey + eyeVector);

    shaded.rgb += DirLight0SpecularColor * GemGlossStrength
        * pow(saturate(dot(worldNormal, halfway)), GemGloss) * occlusion;

    //The girdle, where a real stone's total internal reflection piles light up along the rim.
    float girdle = pow(1 - thickness, GemGirdlePower);

    shaded.rgb += girdle * GemGirdle * stone * occlusion;

    //Contract point 2, through BallEmission (#303): the resting glow follows the occlusion, the beat's
    //swing punches through. In the dye where a cue is painted (#737): see WoolShade.
    shaded.rgb += BallEmission(dyed, input.WorldPosition, occlusion);

    [branch]
    if (GemGlowworms > 0)
    {
        float3 mirrored = reflect(-eyeVector, smoothNormal);
        //The view's cell off the ball's centre (the mesh is the ball at its world size, as `footprint` takes it), one
        //over the whole ball: see the header's warning
        float3 centre = input.WorldPosition - smoothNormal * radius;
        float3 cell = floor(normalize(EyePosition - centre) * GemGlowwormTurn);
        //Each ball its own sky of worms, or every stone in the cluster lit the same faces and the cluster read as one pale
        //pattern: rolled off WHICH ball it is (the instance's seed: the body's handle, a round's serial, a map cell), never
        //off where it is. ⚠ The first build rolled it off the centre rounded to a quarter unit, and a ball that moved rolled
        //again every quarter unit it went: the rounds in the walking gun, the shot and the swinging cluster flashed white
        //faces on and off (#1382, the owner's eye). The seed is scrambled first, so seeds side by side roll apart, and
        //rounded before that: it is a whole number on every instance, but a varying need not carry a constant to its last
        //bit on every card, and a hash reads one ulp off as another ball (cyan speckle inside a facet).
        float identity = frac(floor(input.Seed + 0.5) * 0.6180339887) * 97.0;
        float2 key = facet.xy * 41.3 + facet.z * 17.9 + cell.xz * 5.1 + cell.y * 2.3 + float2(identity, identity * 1.37);
        float roll = Hash21(key);
        float worm = step(1 - GemGlowwormShare, roll) * smoothstep(GemGlowwormLow, GemGlowwormLow + 0.3, mirrored.y);
        //The sparkle (#1384): the facet's centre nudged to a place of the worm's own, in the gem's basis as `local` is, and
        //a disc round it of a few pixels with a one-pixel edge, so a far ball's point fades in coverage instead of boiling.
        //`footprint` is two pixels in units of the ball's radius, and is taken above, outside this branch
        float3 nudge = float3(Hash21(key + 3.7), Hash21(key + 11.3), Hash21(key + 19.1)) * 2 - 1;
        float3 place = normalize(facet + nudge * GemSparkleSpread);
        float pixel = max(footprint * 0.5, 1e-5);
        float reach = min(GemSparklePixels * pixel, GemSparkleMax);
        float sparkle = saturate((reach - length(local - place)) / pixel + 0.5);
        //Scaled by the stone's luminance as the mirror is (GemEnvironmentFloor's note): unscaled, the same cyan on every
        //stone lifted black's luminance from 33 to 39 and pulled brown and olive, a pair Mango hung, from 15 dE to 11.
        //And most of what a lit facet shows is the worm's light carried through the stone, in the stone's own colour (its
        //fire, as the girdle's), the rest the worm's cyan off its face (GemGlowwormFire): all cyan, the same light on red
        //and on orange made them duller twins (7.3 dE to 7.0, the chapter's tightest pair)
        float share = lerp(GemEnvironmentFloor, 1.0, sqrt(saturate(dot(primary, float3(0.2126, 0.7152, 0.0722)))));
        float3 fire = stone / max(dot(stone, float3(0.2126, 0.7152, 0.0722)), 1e-3) * dot(GemGlowwormColour, float3(0.2126, 0.7152, 0.0722));
        shaded.rgb += lerp(GemGlowwormColour, fire, GemGlowwormFire) * (GemGlowworms * GemSparkleGain * share * worm * sparkle * occlusion);
    }

    //Contract point 3, both meanings, PatternPS's arithmetic.
    [branch]
    if (RippleStrength > 0)
    {
        float amount = abs(input.Ripple);
        float peak = max(primary.r, max(primary.g, primary.b));

        float3 lit = shaded.rgb + lerp(primary / max(peak, 1e-3), 1.0, RippleWhiten) * (RippleStrength * amount);
        float3 alarmed = lerp(shaded.rgb, RippleAlarmColor * RippleAlarmBrightness, amount * RippleAlarmCoverage);

        shaded.rgb = input.Ripple < 0 ? alarmed : lit;
    }

    //Contract point 5.
    shaded = ApplySeaSubmerge(shaded, input.WorldPosition);

    return ApplyKillPlaneFade(shaded, input.WorldPosition);
}

float4 GemPS(PatternVertexShaderOutput input) : COLOR
{
    return GemShade(input, false, (ColourCuePaint)0);
}

technique InstancedModelGem
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL PatternVS();
        PixelShader = compile PS_SHADERMODEL GemPS();
    }
};
