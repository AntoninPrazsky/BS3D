//The shared noise library: gradient noise in 2D and 3D, fractal Brownian motion with per-octave rotation,
//ridged fBm, and jittered cellular (Voronoi) distance. This exists because the look of a procedural scene
//is decided by the QUALITY of its fields before anything else: a sum of plane-wave sines - which is what
//the first fantasy scenes were built from - keeps its planes however many terms it has, and the eye reads
//it instantly as the plasma effect of a 1994 demo. Fractal noise with rotated octaves has no planes to
//keep; domain-warping it (feeding one field's output into another's input) is what produces filaments,
//eddies and mixing - the structures real turbulence has and the modern look is made of.
//
//GPU-only, deliberately: unlike Clouds.fxh these fields have NO C# mirror (nothing plants objects on them),
//so the hashes are free to be quality-first. Costs are stated per function because callers budget in noise
//evaluations per pixel; everything here is branchless and derivative-safe (usable where ddx/ddy live).
//
//Included by the scene shaders, since #337 by InstancedModel.fx (for the ice ball's fracture) and since #1318 by
//Blast.fx (for the fireball's Hash21, of which it kept a copy); .fxh edits trigger a rebuild of every .fx that includes them (the Clouds.fxh precedent, verified there).

//--- Hashes (Dave Hoskins' "hash without sine") ------------------------------------------------------
//Sine-based hashes degrade as their argument grows and their period shows in large domains; these stay
//uniform over any range a scene reaches.

float2 NoiseHash22(float2 p)
{
    float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973));
    q += dot(q, q.yzx + 33.33);
    return frac((q.xx + q.yz) * q.zy) * 2.0 - 1.0;
}

float3 NoiseHash33(float3 p)
{
    p = frac(p * float3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yxz + 33.33);
    return frac((p.xxy + p.yxx) * p.zyx) * 2.0 - 1.0;
}

//A cheaper 2D -> 1D hash, frac-and-dot with no sine, and the one the city's windows, the meadow's flowers and
//the forest's and the aurora's floors were each written against in a copy of their own until #581 (four
//byte-identical copies; the two floors had stopped calling theirs). Its constants ARE the look: every lit
//window and every flower sits where this puts it, so it is kept exactly as they wrote it rather than folded
//into the Hoskins pair above.
float Hash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);

    return frac(p.x * p.y);
}

//--- Integer hashes (#674) ------------------------------------------------------------------------------
//For what is rolled once per CELL - a lit window, a flower, a lily pad. Hash21 above is a float hash, and on
//whole-number input its frac(p * 123.34) and frac(p * 456.21) are frac(p * 0.34) and frac(p * 0.21): an exact period
//of 50 cells in x and 100 in y, so a field laid out cell by cell through it repeats in exactly the same arrangement -
//every 40 units across the meadow's small flowers, and six times across the city. These mix a cell's integer
//coordinates instead and have no period any scene reaches.
//
//A seed is a HASH: a word on DirectX, a key under OpenGL ES (below). Callers hold it in a HASH and read it only through
//HashUnit and HashBits, so the two builds share every caller and each its own arithmetic.

#if OPENGL

//OpenGL ES (#1058): Shader Model 3.0 has no integers, no asuint and no bitwise operators, so the phone's build cannot mix
//a word, and a float hash of a float word does not work either. A highp float keeps 24 bits and the frac of a large
//product keeps ten or fewer, so a seed hashed to a float and then salted or sliced came out coarse and lopsided: 64 bins
//over four million cells held chi-squared 3,500 to 200,000 against the integer hash's 50 to 90.
//
//So here a seed is not hashed until it is read. It is its KEY - the cell (x, y), the salts so far (z) and, at a roll, the
//bit slice asked for (w), all whole numbers a float holds exactly - and every roll hashes the whole key afresh: HashKey,
//a four-lane "hash without sine" in Dave Hoskins' manner. Measured in float32 over 2048 x 2048 cells near the origin
//and 6000 out (the 2026-11-05 model): chi-squared 49 to 92 over 64 bins, over 400,000 distinct values, neighbours and
//two rolls of one seed correlated under 0.001, and Tools/LatticeProbe scoring the fields as it scores the integer hash's
//(29 tiles over its null across twenty fields, against the integer hash's 42). Hoskins' own constants were not kept:
//his 0.1030 is 103/1000, and a field through it repeated every 1000 cells in y (correlation 0.974); these repeat at no
//distance under 10,000.
//
//A seed keeps its key, so it costs nothing until read, and each HashUnit or HashBits pays one HashKey (about a dozen
//operations) where the desktop cuts its bits from one word. No CPU code runs this: City.FacadeRoll's integer twin is
//the desktop's, and the facade's kind reaches the phone's shader in the instance, as it reaches the desktop's.
#define HASH float4

//A salt the caller computes, as HashSalt takes it: a float here (Shader Model 3.0 refuses a uint it cannot prove is not
//negative), a uint on the desktop
#define HASH_SALT(x) (x)

static const float4 HASH_LANES = float4(0.10313, 0.11369, 0.13787, 0.09731);

float HashKey(float4 key)
{
    float4 p = frac(key * HASH_LANES);
    p = frac(p + dot(p, p.wzxy + 33.33));
    return frac((p.x * 47.13 + p.y) * (p.z * 31.71 + p.w));
}

//The seed's own roll in [0,1)
float HashUnit(HASH h)
{
    return HashKey(h);
}

//A roll quantised to `count` bits, one apart from every other `first` of the same seed (w carries the slice; a salt
//never touches w, so no slice is any salt's roll)
float HashBits(HASH h, float first, float count)
{
    float steps = exp2(count);
    return floor(HashKey(h + float4(0.0, 0.0, 0.0, first + 1.0)) * steps) / steps;
}

//A cell's seed. The caller floor()s `cell`.
HASH HashCell(float2 cell)
{
    return float4(cell, 0.0, 0.0);
}

//The salt joins z. The deepest chain any caller makes is two salts (the meadow's lily pads), whose key stays a whole
//number a float holds exactly. No two chains a caller makes land on one key.
static const float HASH_SALT_STRIDE = 4099.0;

HASH HashSalt(HASH seed, float salt)
{
    return float4(seed.xy, seed.z * HASH_SALT_STRIDE + salt + 1.0, seed.w);
}

#else

#define HASH uint
#define HASH_SALT(x) ((uint)(x))

//Chris Wellons' lowbias32 finaliser: every output bit depends on every input bit. City.FacadeRoll runs the same
//arithmetic on the CPU, which is what lets the city's generator and its shader roll one answer.
uint HashMix(uint h)
{
    h ^= h >> 16;
    h *= 0x7feb352du;
    h ^= h >> 15;
    h *= 0x846ca68bu;
    h ^= h >> 16;
    return h;
}

//The top 24 bits of a mixed value as a float in [0,1), exactly
float HashUnit(uint h)
{
    return (h >> 8) * (1.0 / 16777216.0);
}

//`count` bits of a mixed value from bit `first` up, as a fraction in [0,1). A mixed value is a finished hash, so the
//rolls that need few bits are cut from one word rather than each paying a mix of its own (the city's windows measured
//a mix per roll at 0.11 ms on a screen of facades).
float HashBits(uint h, uint first, uint count)
{
    return ((h >> first) & ((1u << count) - 1u)) * (1.0 / (1u << count));
}

//A cell's seed, its integer coordinates mixed. The caller floor()s `cell`, so the cast is exact.
uint HashCell(float2 cell)
{
    int2 c = (int2)cell;
    return HashMix(asuint(c.x) * 0x8da6b343u ^ asuint(c.y) * 0xd8163841u);
}

//A further word of a seed, independent of it and of every other salt's
uint HashSalt(uint seed, uint salt)
{
    return HashMix(seed ^ salt * 0xcb1ab31fu);
}

#endif

//--- Gradient noise -----------------------------------------------------------------------------------
//Perlin-style: a random unit-ish gradient per lattice corner, dotted with the offset and blended by a
//QUINTIC fade (C2-continuous - the cubic's discontinuous second derivative shows as faint lattice creases
//once a field feeds a normal). Returns roughly -1..1.

float GradientNoise2(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);

    return lerp(
        lerp(dot(NoiseHash22(i), f),
             dot(NoiseHash22(i + float2(1.0, 0.0)), f - float2(1.0, 0.0)), u.x),
        lerp(dot(NoiseHash22(i + float2(0.0, 1.0)), f - float2(0.0, 1.0)),
             dot(NoiseHash22(i + float2(1.0, 1.0)), f - float2(1.0, 1.0)), u.x), u.y);
}

float GradientNoise3(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    float3 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);

    return lerp(
        lerp(
            lerp(dot(NoiseHash33(i), f),
                 dot(NoiseHash33(i + float3(1, 0, 0)), f - float3(1, 0, 0)), u.x),
            lerp(dot(NoiseHash33(i + float3(0, 1, 0)), f - float3(0, 1, 0)),
                 dot(NoiseHash33(i + float3(1, 1, 0)), f - float3(1, 1, 0)), u.x), u.y),
        lerp(
            lerp(dot(NoiseHash33(i + float3(0, 0, 1)), f - float3(0, 0, 1)),
                 dot(NoiseHash33(i + float3(1, 0, 1)), f - float3(1, 0, 1)), u.x),
            lerp(dot(NoiseHash33(i + float3(0, 1, 1)), f - float3(0, 1, 1)),
                 dot(NoiseHash33(i + float3(1, 1, 1)), f - float3(1, 1, 1)), u.x), u.y), u.z);
}

//GradientNoise3 and its own slope (#1460): x the value, yzw how it climbs along x, y and z. For a height whose normal is
//wanted at every pixel: PerturbNormalFromHeight reads the slope off ddx and ddy, which are one answer for each 2 x 2 block
//of pixels, so a relief a few pixels wide comes out in blocks twice the pixel's size where nothing supersamples it. Cost:
//the same eight hashes, and about a third over GradientNoise3.
float4 GradientNoise3Slope(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    float3 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    float3 du = 30.0 * f * f * (f * (f - 2.0) + 1.0);

    float3 ga = NoiseHash33(i);
    float3 gb = NoiseHash33(i + float3(1, 0, 0));
    float3 gc = NoiseHash33(i + float3(0, 1, 0));
    float3 gd = NoiseHash33(i + float3(1, 1, 0));
    float3 ge = NoiseHash33(i + float3(0, 0, 1));
    float3 gf = NoiseHash33(i + float3(1, 0, 1));
    float3 gg = NoiseHash33(i + float3(0, 1, 1));
    float3 gh = NoiseHash33(i + float3(1, 1, 1));

    float a = dot(ga, f);
    float b = dot(gb, f - float3(1, 0, 0));
    float c = dot(gc, f - float3(0, 1, 0));
    float d = dot(gd, f - float3(1, 1, 0));
    float e = dot(ge, f - float3(0, 0, 1));
    float g = dot(gf, f - float3(1, 0, 1));
    float h = dot(gg, f - float3(0, 1, 1));
    float k = dot(gh, f - float3(1, 1, 1));

    float3 single = float3(b - a, c - a, e - a);
    float3 pair = float3(a - b - c + d, a - c - e + h, a - b - e + g);  //xy, yz, zx
    float all = -a + b + c - d + e - g - h + k;
    float3 uu = u * u.yzx;

    float value = a + dot(u, single) + dot(uu, pair) + u.x * uu.y * all;
    float3 slope = lerp(lerp(lerp(ga, gb, u.x), lerp(gc, gd, u.x), u.y), lerp(lerp(ge, gf, u.x), lerp(gg, gh, u.x), u.y), u.z)
        + du * (single + u.yzx * pair + u.zxy * pair.zxy + uu.yzx * all);
    return float4(value, slope);
}

//--- Fractal Brownian motion --------------------------------------------------------------------------
//Octaves of gradient noise, each about twice the frequency and half the amplitude of the last, the domain
//ROTATED between octaves - without the rotation the octaves' lattices align and their common axes read as
//a grid through the finished field. The octave count is a literal at every call site, so the compiler
//unrolls the loop after inlining. Cost: one gradient-noise evaluation per octave.

static const float3x3 NOISE_ROTATE3 = float3x3(
    0.00, 0.80, 0.60,
    -0.80, 0.36, -0.48,
    -0.60, -0.48, 0.64);

static const float2x2 NOISE_ROTATE2 = float2x2(0.80, 0.60, -0.60, 0.80);

float Fbm2(float2 p, int octaves)
{
    float value = 0.0;
    float amplitude = 0.5;

    //X3557 left on purpose (#713): fxc says the loop runs for 0 or 1 iteration(s) and unrolls it, because some caller passes a
    //constant octave count of 0 or 1 here. That is what it does with every constant-count loop and nothing is wrong; a
    //one-octave twin of this function would be a second copy of the loop to keep in step.
    for (int i = 0; i < octaves; i++)
    {
        value += amplitude * GradientNoise2(p);
        p = mul(NOISE_ROTATE2, p) * 2.02;
        amplitude *= 0.5;
    }

    return value;
}

//Fbm2 with each octave faded out as its own period approaches the pixel, so a field drawn on something
//SMALL on screen loses its detail rather than crawling. `footprint` is the pixel's size in the field's own
//units - the domain p is sampled at - so a caller that scales its domain by a frequency scales its
//footprint by the same frequency; take it from ddx/ddy of that domain, outside any divergent branch.
//An octave of period 1/frequency needs a footprint under half of it, and the fade reaches zero exactly
//there. Note this costs the field VARIANCE with distance, which is the point: the mottle flattens out
//instead of turning into a shimmer. Cost: Fbm2 plus two ALU an octave.

float Fbm2BandLimited(float2 p, int octaves, float footprint)
{
    float value = 0.0;
    float amplitude = 0.5;
    float frequency = 1.0;

    //X3557 left on purpose (#713): fxc says the loop runs for 0 or 1 iteration(s) and unrolls it, because some caller passes a
    //constant octave count of 0 or 1 here. That is what it does with every constant-count loop and nothing is wrong; a
    //one-octave twin of this function would be a second copy of the loop to keep in step.
    for (int i = 0; i < octaves; i++)
    {
        value += amplitude * saturate(1.0 - 2.0 * frequency * footprint) * GradientNoise2(p);
        p = mul(NOISE_ROTATE2, p) * 2.02;
        frequency *= 2.02;
        amplitude *= 0.5;
    }

    return value;
}

//Fbm2BandLimited on a domain STRETCHED along `along`, so the field has a GRAIN. Isotropic noise has none by
//construction, and a surface relief without one reads as gravel rather than as anything lying over - which
//is exactly what is missing when a family of plane-wave sines is replaced by noise, since one of those sines
//always dominated and supplied a direction for free. `stretch` is how many times longer a feature is along
//the axis than across it; 1 is plain Fbm2BandLimited. `along` need not be normalised, and a zero vector is
//legal (it falls back to +X rather than to the NaN normalize() would give, which would take the whole
//surface's shading with it).
//
//The footprint is the caller's as usual, and the stretch only ever makes the domain COARSER along one axis,
//so the caller's unstretched footprint stays an honest bound for both. Cost: Fbm2BandLimited plus a
//normalize and two dots.
float Fbm2Combed(float2 p, float2 along, float stretch, int octaves, float footprint)
{
    float2 axis = dot(along, along) > 1e-6 ? normalize(along) : float2(1.0, 0.0);
    float2 across = float2(-axis.y, axis.x);

    return Fbm2BandLimited(float2(dot(p, axis) / stretch, dot(p, across)), octaves, footprint);
}

//A GUST FIELD: irregular patches of wind, drawn out along it, running downwind (#276). One copy for the four
//ground scenes that need one, for the reason Fbm2Combed above is one copy — the meadow, the savanna and the
//forest each carried the same wind line, character for character, and it was wrong in all three.
//
//WHAT IT REPLACES, because the shape of the mistake is the argument for this function. The wind used to be
//`sin(dot(xz, WindDirection) * frequency + time * speed)`: an infinite plane wave, dead straight, perfectly
//regular, marching at a constant speed for ever. At the authored frequency of 0.15 its wavelength is
//2π/0.15 ≈ **42 world units — wider than the visible field**, so what the player saw was not bands combing
//the grass but the whole ground brightening and darkening under one straight edge sweeping across it. The
//owner reported it as "a strange creeping pattern with no obvious cause", which is exactly what a plane wave
//is: nothing outdoors is that regular, so the eye reads it as an artefact rather than as weather.
//
//A gust is the shape wind actually has over a field — a patch, irregular, longer along the wind than across
//it, travelling downwind and fading. ONE octave of combed noise gives that for about the price of the sine
//it replaces, and being a FIELD rather than a phase it can drive more than brightness: the callers lean
//their relief by the same value they shade with, so the grass bends where the gust is and springs back
//behind it, and the two motions cannot disagree because they are one field.
//
//`frequency` is the reciprocal of a gust's size (0.15 puts one at ~7 world units, not 42), `speed` is how
//fast it travels in world units a second, and the result is roughly [-1, 1] with the typical excursion well
//inside it. The domain is sampled UPWIND of the caller so the pattern travels ALONG `wind`.
static const float WIND_GUST_STRETCH = 4.0;   //a gust is four times longer along the wind than across it
static const float WIND_GUST_GAIN = 3.9;      //one octave rarely leaves ±0.25 on its own; this fills the range

//⚠ ONE OCTAVE, AND THAT IS A MEASURED CEILING RATHER THAN A TASTE (#276). At TWO this fell off an occupancy
//cliff in the two scenes that were already the dearest, and not by a little: on the reference desktop
//(6900XT, Testbed, fixed camera, 1600×900 at ssaa 4, fpscap 400, median of 17 readings) the savanna went
//8.496 → 27.933 ms and the forest 12.788 → 28.011, while the meadow — the same addition, in a cheaper
//shader — went 7.746 → 8.097 and merely started dipping to 28 now and then. Dropped back to one octave, all
//three come home: meadow 7.949, savanna 8.547, forest 12.953, i.e. 0.05–0.20 ms for the whole effect.
//
//It is the same wall `Forest.fx` documents for its own two extras ("cutting either one ALONE saves NOTHING")
//read from the other side: these passes are occupancy-bound, so cost does not scale with work — it steps
//when the shader crosses a register threshold, and a 3.3× frame is what one extra noise evaluation bought.
//**Anything added here has to be re-measured on the savanna and the forest, not on the meadow**, and a
//second octave is not available at any price a scene shader can pay.

float WindGust(float2 xz, float2 wind, float time, float frequency, float speed, float footprint)
{
    float2 p = (xz - wind * (time * speed)) * frequency;

    return clamp(Fbm2Combed(p, wind, WIND_GUST_STRETCH, 1, footprint * frequency) * WIND_GUST_GAIN, -1.0, 1.0);
}

float Fbm3(float3 p, int octaves)
{
    float value = 0.0;
    float amplitude = 0.5;

    //X3557 left on purpose (#713): fxc says the loop runs for 0 or 1 iteration(s) and unrolls it, because some caller passes a
    //constant octave count of 0 or 1 here. That is what it does with every constant-count loop and nothing is wrong; a
    //one-octave twin of this function would be a second copy of the loop to keep in step.
    for (int i = 0; i < octaves; i++)
    {
        value += amplitude * GradientNoise3(p);
        p = mul(NOISE_ROTATE3, p) * 2.02;
        amplitude *= 0.5;
    }

    return value;
}

//--- Ridged fBm ----------------------------------------------------------------------------------------
//1 - |noise| per octave, squared so the ridge lines sharpen, each octave weighted by the last's value so
//detail gathers ON the ridges (Musgrave's trick). This is the field for crests, cracks, filaments and
//strata - anywhere the structure is a NETWORK of lines rather than a mottle. Returns roughly 0..1.

float RidgedFbm2(float2 p, int octaves)
{
    float value = 0.0;
    float amplitude = 0.5;
    float weight = 1.0;

    for (int i = 0; i < octaves; i++)
    {
        float ridge = 1.0 - abs(GradientNoise2(p));
        ridge *= ridge * weight;
        weight = saturate(ridge * 2.0);

        value += ridge * amplitude;
        p = mul(NOISE_ROTATE2, p) * 2.02;
        amplitude *= 0.5;
    }

    return value;
}

float RidgedFbm3(float3 p, int octaves)
{
    float value = 0.0;
    float amplitude = 0.5;
    float weight = 1.0;

    for (int i = 0; i < octaves; i++)
    {
        float ridge = 1.0 - abs(GradientNoise3(p));
        ridge *= ridge * weight;
        weight = saturate(ridge * 2.0);

        value += ridge * amplitude;
        p = mul(NOISE_ROTATE3, p) * 2.02;
        amplitude *= 0.5;
    }

    return value;
}

//--- Cellular (Voronoi) distance ------------------------------------------------------------------------
//Distance to the nearest of a jittered lattice of sites: the field whose LOW values form closed cells and
//whose ridges form the bright web between them - water caustics, cracked earth, cell walls. The jitter
//stays at 0.4 so a site cannot leave the 3x3 neighbourhood the loop reads. Cost: nine hashes.

float Voronoi2(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float best = 8.0;

    [unroll]
    for (int y = -1; y <= 1; y++)
    {
        [unroll]
        for (int x = -1; x <= 1; x++)
        {
            float2 cell = float2(x, y);
            float2 site = cell + 0.5 + 0.4 * NoiseHash22(i + cell);
            float2 toSite = f - site;
            best = min(best, dot(toSite, toSite));
        }
    }

    return sqrt(best);
}

//The distance to the second-nearest site LESS the nearest (F2 - F1): zero exactly on the borders between
//cells, so 1 - saturate(k * edge) lights the WEB between cells rather than their centres - which is what
//water caustics are: the bright net where wavelets focus, running around dark cells.
float VoronoiEdge2(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float best = 8.0;
    float second = 8.0;

    [unroll]
    for (int y = -1; y <= 1; y++)
    {
        [unroll]
        for (int x = -1; x <= 1; x++)
        {
            float2 cell = float2(x, y);
            float2 site = cell + 0.5 + 0.4 * NoiseHash22(i + cell);
            float2 toSite = f - site;
            float d = dot(toSite, toSite);

            second = d < best ? best : min(second, d);
            best = min(best, d);
        }
    }

    return sqrt(second) - sqrt(best);
}

//--- Cellular in three dimensions ------------------------------------------------------------------------
//The same borders-between-cells field on a 3D lattice, and the reason it exists rather than a 2D lookup is
//that a SPHERE has no seamless 2D parameterisation: an azimuth/elevation pair pinches at both poles and
//tears along the atan2 branch cut, and on a ball those three defects sit exactly where the silhouette is.
//Evaluated on an object-space direction this is continuous everywhere on the sphere with nothing to hide.
//
//Returns BOTH halves, because a caller that wants a fracture wants both and the second is nearly free:
//  x = F2 - F1, zero exactly on a border, so 1 - smoothstep(0, w, x) is the web BETWEEN cells;
//  y = the nearest site's own random value in 0..1, which NAMES the cell - what lets each plate of a
//      fracture be shaded differently, a figure the size of a plate rather than of a hairline.
//The jitter stays at 0.4 for the 2D field's reason: a site cannot then leave the 3x3x3 the loop reads.
//Cost: 27 hashes, three times the 2D field's - which is what the third axis costs, and is why a caller
//budgets this as its whole pattern rather than as one term of it.
float2 VoronoiEdgeCell3(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    float best = 8.0;
    float second = 8.0;
    float bestCell = 0.0;

    [unroll]
    for (int z = -1; z <= 1; z++)
    {
        [unroll]
        for (int y = -1; y <= 1; y++)
        {
            [unroll]
            for (int x = -1; x <= 1; x++)
            {
                float3 cell = float3(x, y, z);
                float3 hash = NoiseHash33(i + cell);
                float3 toSite = f - (cell + 0.5 + 0.4 * hash);
                float d = dot(toSite, toSite);

                //All three tests read the OLD best, so they are written before it is updated - the site's
                //identity travels with the winning distance rather than being looked up again afterwards.
                bestCell = d < best ? frac(hash.x * 7.13 + hash.y * 3.71 + hash.z * 11.9) : bestCell;
                second = d < best ? best : min(second, d);
                best = min(best, d);
            }
        }
    }

    return float2(sqrt(second) - sqrt(best), bestCell);
}

//===================================================================================================
//THE HEIGHT FIELD'S NORMAL, IN ONE COPY (#297)
//
//Tilts a normal by a height field using only screen-space derivatives, for the same reason
//InstancedModel.fx CotangentFrame exists: the instance streams carry no tangents and the object-to-world
//rotation never reaches a pixel shader, so the frame is rebuilt from the screen-space derivatives of the
//position and of the height. Christian Schueler, "Bump Mapping Unparametrized Surfaces on the GPU".
//
//IT LIVES HERE BECAUSE IT WAS COPIED TWELVE TIMES. The audit #297 asked for found this function
//character-for-character in eleven scene shaders and in InstancedModel.fx - and, more to the point, found
//that the eleven were NOT all the same function: the mountains and the volcano carried a guard the other
//nine and the instanced shader did not, added where somebody noticed the fault and nowhere else. That is
//the exact shape #297 exists to attack, so the guarded version is now the only version. Every file that
//had a copy already includes this header, so nothing gained an include line for it.
//
//THE GUARD is the determinant floor. At a grazing angle ddx/ddy of the world position go near-degenerate,
//the determinant collapses to zero, and normalize(0) is NaN - which reaches the frame as a black or
//white speck on a far surface. It was found on the mountains' far peaks and it was never theirs alone:
//the dunes, the sea, the moon's regolith and the island's own stone are all height fields seen at
//grazing angles.
//
//⚠ THE FLOOR IS AN AREA, AND WHOSE AREA IT IS DECIDES HOW STRONG THE RELIEF IS. The determinant is the
//pixel's own area on the surface, |dpdx x dpdy| (|dpdx| |dpdy| times the sine of the angle between the
//two), and the tilt comes out as the true slope times determinant / max(determinant, floor). A floor in
//world units (1e-4 below, a pixel of 0.01 units square) is nothing on a landscape, whose pixels are far
//bigger, and everything on a ball half a unit in radius: there a pixel is under 0.01 units whenever the
//ball is more than about 25 display pixels in radius at ssaa 2, and the relief came out at
//(pixel / 0.01)^2 of itself - a seventh on the menu's close pass, full in play. That was #1216's "detail
//only from afar". The scene surfaces near the lens sat under the same floor (the island's cap, the
//stations, the Needles, the ground an intro skims), and it tied their relief to the render's resolution:
//a 4K pixel covers a quarter of a 1080p pixel's area, so where both sat under the floor the same shot drew
//a quarter of the relief at 4K (#1236). Both floors below are a share of the pixel's own size wherever the
//pixel is small, so the tilt is the true slope at every distance; both go through this one body.
float3 TiltNormalByHeight(float3 normal, float3 dpdx, float3 dpdy, float dhdx, float dhdy, float determinantFloor)
{
    float3 r1 = cross(dpdy, normal);
    float3 r2 = cross(normal, dpdx);

    float determinant = dot(dpdx, r1);
    float3 surfaceGradient = sign(determinant) * (dhdx * r1 + dhdy * r2);

    return normalize(max(abs(determinant), determinantFloor) * normal - surfaceGradient);
}

//The floor as a share of |dpdx| |dpdy|, the area the pixel would have if its two derivatives were square
//to each other. The determinant is that times the sine of the angle between them, so the floor engages
//only where they shear towards parallel, the angle closing under asin(RELIEF_FLOOR_SHARE) (30 degrees) -
//on a ball, at the limb where the surface tilts away along a diagonal of the screen, about 75 degrees from
//face-on - and everywhere else the tilt is the true slope, whatever the pixel's size. Where it engages it
//scales the tilt by sine / share, so it guards the near-degenerate frame the world floor guards and
//nothing more. A share, not a size: the styles were tuned at the play camera, where the world floor came
//to about the pixel's own area at the disc's centre and left the relief whole or nearly.
static const float RELIEF_FLOOR_SHARE = 0.5;

//
//The least it can be is there for a pixel with no size at all (both derivatives exactly zero), where the vector normalized
//is this times the normal. ⚠ Its SQUARE has to be a number the GPU keeps: at 1e-20 the squared length was 1e-40, under
//float's smallest normal number, which Direct3D flushes to zero, and the floor was no guard (#1252).
static const float RELIEF_FLOOR_LEAST = 1e-16;

float ReliefFloorOfPixel(float3 dpdx, float3 dpdy)
{
    return max(RELIEF_FLOOR_SHARE * sqrt(dot(dpdx, dpdx) * dot(dpdy, dpdy)), RELIEF_FLOOR_LEAST);
}

//The scenes' world floor, an area of 1e-4 world units squared (a pixel 0.01 units across), is kept as a
//CEILING on the pixel's share: a scene's floor is the smaller of the two. Where a pixel covers more than
//that (a surface seen face-on beyond about 40 units of the lens at 3840 x 1600 and ssaa 2) the floor is the one
//every scene was tuned under, so a far peak seen edge-on is guarded as it always was and nothing far
//moves; under it the floor is the pixel's share and the relief stays whole as the lens closes in. The
//share alone would floor a far grazing frame harder than the world floor did (half a large pixel against
//1e-4), which is a change nobody asked of the mountains' ridgelines.
static const float SCENE_RELIEF_FLOOR = 1e-4;

float3 PerturbNormalFromHeight(float3 normal, float3 worldPosition, float height)
{
    float3 dpdx = ddx(worldPosition);
    float3 dpdy = ddy(worldPosition);

    return TiltNormalByHeight(normal, dpdx, dpdy, ddx(height), ddy(height),
        min(ReliefFloorOfPixel(dpdx, dpdy), SCENE_RELIEF_FLOOR));
}

//The balls' entry: the pixel's share alone, which #1216 tuned every style under. The world ceiling would
//differ from it only on a small far ball's limb, and it is left out so the balls' programs stay the ones
//#1216 measured.
float3 PerturbNormalFromHeightAtAnySize(float3 normal, float3 worldPosition, float height)
{
    float3 dpdx = ddx(worldPosition);
    float3 dpdy = ddy(worldPosition);

    return TiltNormalByHeight(normal, dpdx, dpdy, ddx(height), ddy(height), ReliefFloorOfPixel(dpdx, dpdy));
}
