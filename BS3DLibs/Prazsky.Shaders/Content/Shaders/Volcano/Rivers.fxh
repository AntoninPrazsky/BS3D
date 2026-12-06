//Volcano.fx's rivers (#1317): the lava fronts' lobes, the rivers sampled at a point, their glow and the field's
//cracks.

//--- Rivers ------------------------------------------------------------------------------------------------

//The reduced program's flow front (#540): lobes from two sines of the world position in place of the gradient noise
//the full program bends each front by. That noise sat inside the loop over the rivers, so every pixel of the terrain
//paid for five of them, flow or not - on the APU at Low it was worth about 0.9 ms of the frame on its own - and two
//crossed sines still end a flow in lobes rather than on a circle, which is all the eye reads of a front a hundred
//units off.
float FrontLobes(float2 p, float r, int i)
{
    return 0.6 * sin(dot(p, float2(0.061, 0.047)) + i * 2.3) * sin(dot(p, float2(-0.043, 0.071)) + r * 0.004 + i * 1.1);
}

//Signed angular difference wrapped into (-π, π], so a river whose bearing sits near the seam is still one
//river and not two half ones.
float AngleDelta(float a, float b)
{
    float d = a - b;
    return d - TWO_PI * floor((d + 3.14159265) / TWO_PI);
}

struct RiverSample
{
    float Mask;     //1 on the flow, feathered to 0 at its edge
    float Halo;     //a wider, softer field: the band of ground the flow is heating
    float Along;    //distance down the flank, already scrolled - the flow's own coordinate. What the melt
                    //carries is drawn in it; what is fixed in the channel (its fissures) in ConeR instead
    float Across;   //SIGNED distance across the flow from its centre line, so a pattern drawn in it is not
                    //mirrored about that line
    float HalfWidth;//the nearest flow's own half-width here, which Across is read against
    float Reach;    //how far from the cone's axis the nearest flow's front stops
    float ConeR;    //distance from the cone's axis, which the summit's own heat is a function of
};

//The nearest river at a world point. A loop over a UNIFORM count with no gradient operation inside it: everything the
//pixel needs from the rivers comes out of this one call, on the flow and off it alike. The one branch inside skips a
//flow the pixel is past the reach of, which diverges only along a flow's edge (a flow is a band on the screen).
RiverSample SampleRivers(float2 p, float footprint, uniform bool fullDetail)
{
    float2 d = p - ConeCenterXZ;
    float r = length(d);
    float bearing = atan2(d.y, d.x);

    RiverSample best;
    best.Mask = 0.0;
    best.Halo = 0.0;
    best.Along = 0.0;
    best.Across = 1e6;
    best.HalfWidth = RiverWidth;
    best.Reach = ConeRadius;
    best.ConeR = r;

    //As far across as any flow reaches: its widest half-width (the sine and the summit's narrowing below never pass 1.2
    //and 1 of RiverWidth) times its halo, or plus the footprint's feather where that is wider (#1038)
    float edge = footprint * 0.5;
    float reach = RiverWidth * 1.2 * max(HaloWidth, 1.0) + edge;

    ARRAY_LOOP(i, RiverCount, MAX_RIVERS)
    {
        //A flow wanders on the way down rather than running true - the wander is a function of the RADIUS,
        //so it bends the river's course and does not merely wobble its edges.
        float wander = RiverWander * sin(r * 0.017 + i * 2.13) * saturate(r / ConeRadius);
        float across = AngleDelta(bearing, RiverBearing[i] + wander) * r;

        //A pixel past a flow's reach takes nothing from it: its mask and its halo are 0 there, and it cannot be the
        //nearest flow of a pixel some flow covers, whose across is inside that flow's reach. Its coordinates are read
        //only where the mask is (FlowRadiance), so skipping it changes no pixel; most of the cone is far from every
        //flow, and the front, the width and the smoothsteps below were the bulk of Low's flank program (#1038).
        //A data branch with no gradient operation inside, the footprint taken by the caller
        [branch]
        if (abs(across) >= reach)
            continue;

        //The front: the flow thins and stops somewhere down the flank, each river at its own reach, with a
        //noisy edge so it ends in a lobed front rather than on a circle.
        float front = 1.0 - smoothstep(RiverReach[i] * 0.82, RiverReach[i] + 24.0 * (fullDetail ? GradientNoise2(p * 0.01 + i) : FrontLobes(p, r, i)), r);

        //Feathered against the pixel footprint as well as the width, or a river narrower than a pixel out
        //near the horizon turns into a crawling dashed line. And NARROW UNDER THE SUMMIT (#509): a flow
        //leaves its vent as a channel and spreads as the slope eases, and at full width from the rim the five
        //flows between them paved the whole upper cone - which no reference drew.
        float halfWidth = RiverWidth * (0.75 + 0.45 * sin(r * 0.026 + i * 1.7))
            * lerp(0.4, 1.0, smoothstep(CraterRadius, ConeRadius * 0.55, r));
        float mask = (1.0 - smoothstep(halfWidth * 0.55 - edge, halfWidth + edge, abs(across))) * front;

        //The heated BAND either side of the flow. HaloWidth is a multiple of the river's own half-width, and
        //it is a dial because the first pass had it at six and the arena stands on the river that passes it:
        //the halo swallowed the whole foreground and the entire plain glowed orange.
        float halo = (1.0 - smoothstep(halfWidth, halfWidth * HaloWidth, abs(across))) * front;

        //The nearest flow wins the coordinates the crust is drawn in; the masks take the strongest, so two
        //rivers that meet high on the flank merge instead of one cancelling the other.
        bool nearer = abs(across) < abs(best.Across);
        best.Across = nearer ? across : best.Across;
        best.Along = nearer ? r - VolcanoTime * RiverSpeed : best.Along;
        best.HalfWidth = nearer ? halfWidth : best.HalfWidth;
        best.Reach = nearer ? RiverReach[i] : best.Reach;

        best.Mask = max(best.Mask, mask);
        best.Halo = max(best.Halo, halo);
    }

    return best;
}

//A thin bright line on the zero contour of a noise value, band-limited against how many noise units one
//pixel spans. Near, a hairline of full strength with a crisp edge; far, the line WIDENS to the pixel and
//DIMS in proportion, so its average brightness over an area stays what it was near instead of either
//crawling or vanishing. The flat core is what makes it a line: a profile falling off from its centre all
//the way out reads as a soft glowing worm at every distance, which is what the first cut drew.
float GlowLine(float n, float width, float unitsPerPixel)
{
    float spread = width + unitsPerPixel;
    return (1.0 - smoothstep(width * 0.5, spread, abs(n))) * (width / spread);
}

//The cracks in the lava field: a hairline on the zero contour of a two-octave noise, a fixed WORLD width wide
//and antialiased off the noise's own SLOPE - |n| / (|grad n| * footprint) is the distance to the contour in
//pixels, to first order, however steep or shallow the field happens to be there. The first cut thresholded |n|
//against one assumed steepness, as the rivulets do, and near a saddle of the noise - where the field lingers
//close to zero across a wide area - that painted fat orange blobs. The second took the slope as fwidth(n),
//which cannot sit in a branch, so every pixel of the field paid for a crack only a few patches have. The
//slope comes analytically out of Clouds.fxh's CloudNoiseD instead, so this runs inside one. Two octaves, so
//the line is jagged the way a crack in rock is; one octave's contour is a smooth curve and reads as a glowing
//wire laid on the ground. Narrower than a pixel, the line dims in proportion rather than thinning away.
float FieldCracks(float2 xz, float footprint)
{
    float2 q = xz * FIELD_CRACK_SCALE;
    float3 coarse = CloudNoiseD(q);
    float3 fine = CloudNoiseD(q * 2.7 + 3.1);

    float n = coarse.x + 0.35 * fine.x;
    float2 slope = (coarse.yz + 0.35 * 2.7 * fine.yz) * FIELD_CRACK_SCALE;

    float pixels = abs(n) / max(length(slope) * footprint, 1e-6);
    float halfPixels = FIELD_CRACK_HALF_WIDTH / max(footprint, 1e-4);
    return (1.0 - smoothstep(halfPixels, halfPixels + 1.0, pixels)) * saturate(2.0 * halfPixels)
        * saturate(1.0 - footprint * FIELD_CRACK_SCALE * 4.0);
}
