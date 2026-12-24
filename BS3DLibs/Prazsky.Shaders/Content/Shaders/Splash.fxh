//The ring a ball leaves where it goes into the water (#1361): the one shape Breakers.fx lays on the sea, the lagoon and the
//meadow's pond and Cavern.fx on its lake, so the four waters answer alike and each lights it as its own water. WaterSplashes.cs holds the splashes
//and SplashRenderer.cs writes them, four registers each:
//
//  0  xyz = where the ball went in, on the surface as it stands this frame, w = the splash's age in seconds
//  1  x = how hard it struck, 0..1, y = its roll, 0..1, z = how much of it is seen, 0..1,
//     w = the crown's size in a ball's own (1 in every water but the meadow's pond, #1422)
//  2  the surface round it: xy = its slope along x and z, zw = its bend along them (SeaSurface.Patch; 0 on still water)
//  3  rgb = the light white water gathers there, linear
//
//Include Noise.fxh first.

#define MAX_SPLASHES 16
#define SPLASH_REGISTERS 4
#define TAU_SPLASH 6.2831853

//How long a splash lasts, seconds: WaterSplashes.LIFE
static const float SPLASH_LIFE = 2.6;

//How far out the first ring has run
float SplashFront(float age, float strength)
{
    return 0.45 + 2.5 * pow(max(age, 1e-4), 0.75) * (0.8 + 0.35 * strength);
}

//The half width of the square a splash's ring is drawn on
float SplashExtent(float age, float strength)
{
    return SplashFront(age, strength) + 0.6;
}

//The surface `offset` away from where the ball went in, `footprint` of a world unit to the pixel. x = the height, -1..1, y = the
//slope outwards, both dying as the ring runs out; z = the froth, 0..1: a patch where the ball went in, eaten away, and a broken
//thread on the first crest
float3 SplashSurface(float2 offset, float age, float strength, float seed, float footprint)
{
    float r = length(offset);
    float front = SplashFront(age, strength);
    float wavelength = 0.75 + 0.42 * age;
    float behind = (front - r) / wavelength;

    //Three rings and no more, the first the highest, none finer than the pixels can hold
    float packet = smoothstep(-0.45, 0.05, behind) * exp(-0.75 * max(behind, 0.0)) * saturate(2.0 - 4.0 * footprint / wavelength);
    float left = saturate(1.0 - age / SPLASH_LIFE);
    float life = saturate(age * 9.0) * pow(max(left, 1e-4), 1.4) * lerp(0.6, 1.0, strength);
    float height = cos(TAU_SPLASH * behind) * packet * life;
    float slope = sin(TAU_SPLASH * behind) * packet * life;

    //Froth and not paint: a patch that thins from its middle out, torn along its rim and full of holes, each octave gone by the time a
    //pixel holds one of its cells
    float2 grain = offset * 1.9 + seed * 57.0;
    float torn = GradientNoise2(grain) + 0.6 * GradientNoise2(grain * 2.7 + 9.1);
    float holes = GradientNoise2(grain * 4.3 + 3.7) * saturate(1.5 - footprint * 8.0)
        + 0.8 * GradientNoise2(grain * 9.7 + 21.0) * saturate(1.5 - footprint * 18.0);
    float reach = (0.75 + 0.8 * age) * (0.7 + 0.5 * strength);
    float standing = saturate(1.0 - age / 1.6);
    float patchy = saturate(1.3 - r / reach + torn * 0.6 + holes * 0.8 - 0.5 * (1.0 - standing));
    float froth = smoothstep(0.05, 0.85, patchy) * standing * smoothstep(reach * 1.25, reach * 0.7, r);
    float thread = saturate(1.0 - abs(behind) * 3.6) * smoothstep(-0.35, 0.3, torn + holes * 0.7) * saturate(1.0 - age / 2.1) * saturate(age * 9.0);
    return float3(height, slope, saturate(froth + 0.65 * thread) * lerp(0.6, 1.0, strength));
}
