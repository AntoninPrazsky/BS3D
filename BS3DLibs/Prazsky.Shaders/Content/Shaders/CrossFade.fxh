//The cross-fade of one thing drawn as two (#1282): over a band of distance a far tree and the nearer one that replaces it
//are both drawn, each cut by the complement of the other's dither, so a tree turns into its better self without a cut. Both
//stay opaque and both write depth; nothing is blended and nothing is sorted. A draw of one thing at +t (going) and of the
//other at -t (arriving) covers every pixel once - ModelInstance.Dissolve's contract, which the balls' colour crossings keep
//too, through a noise of their own.
//
//WHY NOT THE BALLS' NOISE (DissolveNoise, BallCommon.fxh). That is a hash over blocks a display pixel or more across,
//because a ball crossing is meant to be SEEN. This one is meant not to be: an ordered 8 x 8 matrix over the target's own
//pixels, which High and Ultra draw twice as fine each way as the display (the only tiers that have anything to cross).
//Every 2 x 2 block of it holds one value of each quarter, so the resolve turns the dither into a blend in quarter steps
//with nothing left over: measured over a flat half, a hash leaves a deviation of 0.25 a display pixel, interleaved
//gradient noise 0.12 and this 0.00 (0.12 at its worst, between the quarters).
//
//Arithmetic and no bit operations, so Shader Model 3.0 compiles it as 5.0 does.

float CrossFadeOrder2(float2 cell)
{
    cell = floor(cell);
    return frac(cell.x * 0.5 + cell.y * cell.y * 0.75);
}

//The matrix's value at a target pixel (SV_POSITION's xy in a pixel shader), in (0, 1): never 0, so a share of 0 keeps all
float CrossFadeOrder(float2 pixel)
{
    return CrossFadeOrder2(pixel * 0.25) * 0.0625 + CrossFadeOrder2(pixel * 0.5) * 0.25 + CrossFadeOrder2(pixel) + 0.0078125;
}

//Cuts a pixel of something crossing: share 0 draws it whole, above 0 it is going (gone at 1), below 0 arriving (whole at -1)
void CrossFadeClip(float2 pixel, float share)
{
    float order = CrossFadeOrder(pixel);
    clip(share >= 0 ? order - share : -share - order);
}
