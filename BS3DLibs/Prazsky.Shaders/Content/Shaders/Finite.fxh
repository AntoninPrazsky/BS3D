//A RADIANCE THAT IS A NUMBER (#1252). A pass that blurs the scene reads each texel into many pixels, and an average with
//one NaN in it is a NaN: one bad texel of a 2560x1440 scene came out of the glare's pyramid as a black octagon a third of
//the screen tall (the Testbed's nancheck=plant). So every pass that spreads the scene takes it through here first, and a
//texel some driver divided by zero in stays the one dark pixel it is.
//
//⚠ max() and min(), never isnan(), isinf() or isfinite(): the compiler is allowed to assume there are none
//(refactoringAllowed) and takes the test away without a word - isfinite(x) ? x : 0 compiles to a plain mov. max() is an
//instruction, and Direct3D defines it to return the operand that IS a number, so it has to come first: min() alone would
//turn a NaN into the limit. GLSL leaves a NaN in max() to the driver, so under GL this is a hope and not a promise.
//
//⚠ THE SAME TRAP ROUND A SINE, for whoever guards a pow() or a sqrt(): the compiler takes sin() and cos() to lie within 1,
//and Direct3D lets a GPU be 0.0008 past it. So saturate(0.5 + 0.5 * sin(x)), saturate(1 - abs(sin(x))) and max(.., 0) round
//either are all compiled away, and a base a hair under zero reaches the pow: a NaN on that card and none on this one. A limit
//ABOVE zero stays: max(0.5 + 0.5 * sin(x), 1e-6). Tools/shader-sine-guards.py finds them in the compiled programs.
//
//The limit is for an infinity, which is no brighter a thing to say than any other overflow. The brightest the game has been
//measured to draw is under a tenth of it (docs/rendering/strict-drivers.md), so nothing real is touched.
static const float RADIANCE_LIMIT = 1000.0;

float3 Finite(float3 radiance)
{
    return min(max(radiance, 0.0), RADIANCE_LIMIT);
}

float4 Finite(float4 radiance)
{
    return min(max(radiance, 0.0), RADIANCE_LIMIT);
}
