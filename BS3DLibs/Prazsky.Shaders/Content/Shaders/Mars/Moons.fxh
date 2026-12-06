//Mars.fx's moons (#1317): Phobos and Deimos, their bodies and craters, and the pass that draws them over the dome.
//The MarsMoons technique stays at the end of Mars.fx.

//=====================================================================================================
//The moons: Phobos and Deimos, drawn over the dome (see the header for why this is a separate full-screen
//pass rather than part of the terrain shader above - they stand against the SKY, which MarsTerrainPS never
//touches).
//=====================================================================================================

//The two bodies' shapes (#744): semi-axes across the sky (the configured angular radius, so always 1), up the
//sky and along the line of sight, and the outline's tilt in the sky plane. Both moons are tidally locked with
//their long axis on Mars, so from the ground that axis points at the camera and the outline is the two shorter
//ones: Phobos's 27 x 22 x 18 km shows as a 1 : 0.8 potato end-on, Deimos's 15 x 12 x 10 km as 1 : 0.83. A sphere
//was what made Phobos a disc punched out of the dome.
static const float3 PHOBOS_AXES = float3(1.0, 0.8, 1.2);
static const float PHOBOS_TILT = 0.45;   //radians
static const float3 DEIMOS_AXES = float3(1.0, 0.83, 1.15);
static const float DEIMOS_TILT = -0.3;

//Stickney, Phobos's one great crater, a third of the body across: in body space (x across the sky, y up it, z
//away from the camera), on the Mars-facing hemisphere towards the upper limb, where the high sun rakes it.
static const float3 STICKNEY_CENTRE = float3(0.35, 0.5, -0.79);
static const float STICKNEY_RADIUS = 0.42;
//The grooves' common axis: Phobos's parallel striations, chains of pits running round the body.
static const float3 GROOVE_AXIS = float3(0.8, -0.35, 0.5);

//The gain the old disc lit its sunward side by, kept: MarsMoonsConfig's reflectances are tuned against it.
static const float MOON_SUN_GAIN = 1.35;

//One crater's slope at `s`, a point of the body's unit sphere: a parabolic bowl inside `radius` with a raised rim
//just outside it, as the tangent vector the surface normal tilts away by. Analytic, so the [branch] it runs under
//holds no gradient op. `depth` is the bowl's depth over its radius, so a crater's slopes do not depend on its
//size. `centre` need not lie on the sphere: a ball cut by the sphere still rims a round crater.
float3 CraterTilt(float3 s, float3 centre, float radius, float depth)
{
    float3 away = s - centre;
    float x = length(away) / radius;

    //d/dx of depth * (min(x, 1)^2 - 1) + 0.35 * depth * exp(-((x - 1) / 0.25)^2), the bowl and its rim
    float rimX = (x - 1.0) / 0.25;
    float slope = depth * ((x < 1.0 ? 2.0 * x : 0.0) - 2.8 * rimX * exp(-rimX * rimX));

    float3 tangent = away - s * dot(away, s);
    return tangent * (slope / max(length(tangent), 1e-5));
}

//A field of small craters, one per cell of a 3D lattice laid over the unit sphere: the single-cell trick the
//terrain's craters use, with every crater's rim (it has died away by 1.6 radii) kept inside its own cell so no
//cell boundary ever cuts one.
float3 CraterCells(float3 s, float frequency, float depth, float salt)
{
    float3 cell = floor(s * frequency);
    float3 h = NoiseHash33(cell + salt);    //-1..1

    float3 centre = (cell + 0.5 + h * 0.12) / frequency;
    float radius = (0.17 + 0.05 * h.x) / frequency;     //0.12..0.22 of a cell, 0.12 + 0.22 * 1.6 < 0.5
    float present = step(-0.4, h.z);                     //seven cells in ten carry one

    return CraterTilt(s, centre, radius, depth) * present;
}

//One moon's body: the ray is intersected with the ellipsoid by scaling both into the space where the ellipsoid
//is the unit sphere (Moon.fx's Earth's ray-sphere test, on a scaled ray), and the craters, the grooves and a
//low-frequency lumpiness then tilt the normal on that sphere. Returns the radiance the moon itself sends towards
//the camera, before the air; `coverage` is the antialiased 0..1 the caller composites by. `detail` scales the
//small craters, the lumps and the mottling (Deimos is smoother: its regolith has filled them); `stickney` is 1
//for the body that carries Stickney and its grooves.
float3 MoonBody(float3 dir, float3 moonDirection, float angularRadius, float3 albedo, float3 axes, float tilt,
                float detail, float stickney, float pixelAngle, out float coverage)
{
    //The body's frame: across the sky and up it, tilted in the sky plane, and along the line of sight (a moon a
    //config stands at the zenith takes its "up" from +Z instead of the world's up)
    float3 skyUp = abs(moonDirection.y) > 0.999 ? float3(0.0, 0.0, 1.0) : float3(0.0, 1.0, 0.0);
    float3 across = normalize(cross(skyUp, moonDirection));
    float3 up = cross(moonDirection, across);
    float sine, cosine;
    sincos(tilt, sine, cosine);
    float3 axisA = across * cosine + up * sine;
    float3 axisB = up * cosine - across * sine;

    //The camera at the origin and the centre `distance` radii out, in the space where the body is the unit sphere
    float distance = 1.0 / max(sin(angularRadius), 1e-4);
    float3 origin = float3(0.0, 0.0, -distance / axes.z);
    float3 ray = float3(dot(dir, axisA), dot(dir, axisB), dot(dir, moonDirection)) / axes;

    //The ray's closest approach to the centre: under 1, it hits. A slow wobble of the outline makes the
    //silhouette a lump rather than an ellipse.
    float rayLength2 = dot(ray, ray);
    float3 closest = origin - ray * (dot(origin, ray) / rayLength2);
    float miss = length(closest);
    float outline = 1.0 + 0.05 * GradientNoise3(closest / max(miss, 1e-4) * 2.3 + 5.1);

    //One pixel's angle, carried into the scaled space (an angle moves the point `distance` times as far, then
    //over the outline's semi-axes)
    float edge = max(pixelAngle * distance * 1.6 / (axes.x + axes.y), 1e-5);
    coverage = 1.0 - smoothstep(outline - edge, outline + edge, miss);

    //The near surface; where the wobble reaches past the ellipsoid, the limb's own closest point
    float3 s = normalize(closest - ray * sqrt(max(1.0 - miss * miss, 0.0) / rayLength2));

    //Craters and lumps, as one tilt of the unit sphere's normal
    float3 tilted = CraterTilt(s, normalize(STICKNEY_CENTRE), STICKNEY_RADIUS, 0.22) * stickney;
    tilted += (CraterCells(s, 2.6, 0.3, 1.7) + CraterCells(s, 5.5, 0.26, 7.3) + CraterCells(s, 11.0, 0.14, 4.9)) * detail;
    float3 lump = float3(GradientNoise3(s * 1.6 + 3.1), GradientNoise3(s * 1.6 + 11.7), GradientNoise3(s * 1.6 + 23.3));
    tilted += (lump - s * dot(lump, s)) * 0.7 * detail;

    //Back to world space through the ellipsoid's scale: the gradient of x^2/a^2 + y^2/b^2 + z^2/c^2
    float3 scaled = (s - tilted) / axes;
    float3 normal = normalize(scaled.x * axisA + scaled.y * axisB + scaled.z * moonDirection);

    //The surface: mottled, and on Phobos crossed by the faint dark lines of its grooves
    float3 surface = albedo * (1.0 + 0.9 * detail * Fbm3(s * 3.5 + 2.0, 3));
    float groove = sin(dot(s, normalize(GROOVE_AXIS)) * 34.0 + 2.5 * GradientNoise3(s * 2.7));
    surface *= 1.0 - 0.12 * stickney * smoothstep(0.75, 1.0, groove);

    //Regolith scatters by Lommel-Seeliger rather than Lambert: the lit side stays bright out to the limb, which
    //is what reads as a moon; mixed with Lambert, the terminator stays soft.
    float sunCos = saturate(dot(normal, SunDirection));
    float viewCos = saturate(-dot(normal, dir));
    float lit = lerp(sunCos, 2.0 * sunCos / max(sunCos + viewCos, 1e-3), 0.6);

    //Marsshine: from either moon Mars fills a great part of the sky, lit by the same sun. Its centre lies behind
    //the camera and below it - the moon stands roughly 1.8 times as far from the camera as the camera does from
    //the planet's centre - so the side the camera sees is the side Mars lights, and it is never black.
    float3 towardMars = normalize(-moonDirection * 1.8 - float3(0.0, 1.0, 0.0));
    float shine = saturate(dot(normal, towardMars));

    return surface * (SunColor * (lit * MOON_SUN_GAIN) + MarsshineColor * shine);
}

//The body's bounding cone over its angular radius: the outline at most 5 % past its largest semi-axis (axes.x = 1),
//and room for the antialiasing. MarsBackdrop.MOON_CONE_SCALE is this figure: the pass is scissored to the box this cone
//and a pixel's footprint make on the screen (#1138), so a pixel outside it must be one this program writes nothing to.
static const float MOON_CONE_SCALE = 1.08;

//The cheap test every pixel of the pass runs: only those inside the body's bounding cone (MOON_CONE_SCALE, and a
//pixel's antialiasing) run MoonBody. The body is assigned in the branch rather than returned from it, so nothing is
//left uninitialised on the way out (#713).
float3 MoonDisc(float3 dir, float3 moonDirection, float angularRadius, float3 albedo, float3 axes, float tilt,
                float detail, float stickney, float pixelAngle, out float coverage)
{
    float3 color = 0.0;
    coverage = 0.0;

    [branch]
    if (angularRadius > 0.0 && dot(dir, moonDirection) > cos(angularRadius * MOON_CONE_SCALE + pixelAngle))
        color = MoonBody(dir, moonDirection, angularRadius, albedo, axes, tilt, detail, stickney, pixelAngle, coverage);

    return color;
}

struct MarsMoonsVertexOutput
{
    float4 Position : SV_POSITION;
    float3 Ray : TEXCOORD0;
};

MarsMoonsVertexOutput MarsMoonsVS(float3 position : POSITION0)
{
    MarsMoonsVertexOutput output;

    //The quad arrives already in normalized device coordinates; z = w puts it on the far plane, so
    //DepthStencilState.DepthRead passes it wherever the terrain has not already written something nearer
    //(space's trick, and Moon.fx's own reason for drawing its sky after its terrain, not before). It is the whole
    //frame's quad even where MarsBackdrop scissors it to the moons' boxes (#1138), so every interpolant, and every
    //derivative of one, is the full-screen pass's.
    output.Position = float4(position.xy, 1.0, 1.0);

    output.Ray = mul(float4(position.xy, 1.0, 0.0), ViewRayBasis).xyz;

    return output;
}

float4 MarsMoonsPS(MarsMoonsVertexOutput input) : COLOR
{
    float3 dir = normalize(input.Ray);

    //This pixel's angular footprint (Space.fx's Frobenius-norm trick, isotropic in the camera's bearing).
    float pixelAngle = max(sqrt(dot(ddx(dir), ddx(dir)) + dot(ddy(dir), ddy(dir))), 1e-6);

    float deimosCoverage;
    float3 deimos = MoonDisc(dir, DeimosDirection, DeimosAngularRadius, DeimosColor, DEIMOS_AXES, DEIMOS_TILT,
                             0.45, 0.0, pixelAngle, deimosCoverage);

    float phobosCoverage;
    float3 phobos = MoonDisc(dir, PhobosDirection, PhobosAngularRadius, PhobosColor, PHOBOS_AXES, PHOBOS_TILT,
                             1.0, 1.0, pixelAngle, phobosCoverage);

    //Phobos composited over Deimos, premultiplied - the two never actually overlap at the shipped directions,
    //but the nearer moon should win if a level's own config ever moves them together.
    float3 color = phobos * phobosCoverage + deimos * (deimosCoverage * (1.0 - phobosCoverage));
    float coverage = phobosCoverage + deimosCoverage * (1.0 - phobosCoverage);

    //Through the air: the moon's own light arrives dimmed by MoonTransmission, and the daylight the dust
    //scatters between the camera and the moon is still in front of it, MoonAirlight of the dome behind. That is
    //how a daytime moon looks: its shadowed side sinks most of the way into the sky instead of reading as a hole
    //cut in it (#744). BlendState.AlphaBlend is premultiplied, out = rgb + dome * (1 - a), so everywhere neither
    //moon covers stays the dome and terrain already drawn - unlike Moon.fx's opaque sky pass.
    return float4(color * MoonTransmission, coverage * (1.0 - MoonAirlight));
}
