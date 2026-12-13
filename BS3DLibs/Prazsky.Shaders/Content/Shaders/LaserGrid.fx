//The floor alarm: a grid of red laser beams hovering on the plane a ball's surface would touch at the
//moment the level is lost, shown while the descending ceiling is within GameplayScreen.LASER_WARN_STEPS more steps of
//pushing the cluster past the death line (GameplayScreen.UpdateLaserWarning owns the trigger; LaserGrid.cs owns the
//beams), and the four soft cones that project it from the emitters' lenses in the funnel (#874). The C#
//side bakes one static ribbon per beam - a strip of quads along its bowed path (LaserNetShape, #941) - and one
//per cone; each row of a ribbon carries the point it stands on, which way the path runs there and its own
//half-width and gain, so nothing is rebuilt or re-uploaded per frame - and drives the whole net with three
//per-frame uniforms: the camera, the pulsing intensity (computed on the CPU) and the wall clock for the
//shallow wave running along each beam. Every row is billboarded about its path's own direction exactly as
//ShotTrail.fx billboards the launch smear, and here it is load-bearing rather than nice: the play camera
//stands barely below the grid's plane, so a flat ribbon lying in it would be seen edge-on and vanish; a
//cone is the same billboard widening along its axis, which is what a lit cone looks like from any side.
//Drawn additively in linear radiance far over GLARE_THRESHOLD - a red needs a channel near 2.6 before its
//luminance clears 0.55, which is why the colour is the ceiling alarm's own (6, 0.15, 0.1) - so the beams
//bloom red through the glare; depth-read but writing no depth, so the island, the gun and any ball in front
//hide them. Loaded only by the Game (nothing else has a descending ceiling). SM 5.0.
//
//The net's other colours (#1355, LaserNetSpots.cs): blue where a released ball falls through it ("this passage is fine"),
//the whole net when the red does not light it (CoolIntensity) and only round each such ball when it does, and a hotter
//shade, orange to yellow-white, round each ball of the cluster it is cutting. Both come from one array of spots (a GL
//shader may index only one), each a ball's centre and a weight whose sign says which, and the tint follows the ball in
//three dimensions: the beams within a reach of its centre take it, so it comes up as the ball nears and goes as it leaves.

#include "ShaderTarget.fxh"

float4x4 View;
float4x4 Projection;
float3 CameraPosition;

float3 LaserColor;      //linear radiance, already far over the glare threshold (the ceiling alarm's red)
float LaserIntensity;   //the whole grid's envelope x pulse, 0..1, computed on the CPU per frame
float Time;             //wall-clock seconds, for the wave below

//The net's other colours (#1355): see the header
#define MAX_SPOTS 12
float4 Spots[MAX_SPOTS];  //(a ball's centre, weight): + a cluster ball the net cuts, - a released ball falling through, 0 none
float CoolIntensity;      //the whole net's blue light, 0..1: a net the red does not light, for a ball falling through
float3 CoolColor;         //linear radiance; light blue, mostly green, so it clears the glare as the red does
float3 HotEdgeColor;      //the hot shade at the edge of a cut's tint: orange
float3 HotCoreColor;      //and over the ball it cuts: yellow-white

//How far from a ball's centre its tint reaches along the beams, in world units: a cut's just past the ball's own surface,
//a falling ball's a little wider, so the blue gathers round it as it comes
static const float HOT_REACH = 1.3;
static const float COOL_REACH = 2.2;

//The whole net's blue is brighter round the falling ball than across the rest: this share everywhere, the rest gathered
static const float COOL_SPREAD = 0.55;

//The wave: a shallow brightness ripple travelling along every beam, so the grid reads as energized
//rather than as painted lines. Shallow on purpose - the alarm is the PULSE, which arrives whole in
//LaserIntensity; this only keeps the beams visibly alive between its peaks.
static const float WAVE_FREQUENCY = 1.7;    //radians per world unit along the beam
static const float WAVE_SPEED = 6.0;        //radians per second, so a crest runs a few units a second
static const float WAVE_DEPTH = 0.15;

//The white filament inside the red: at this radiance the beam's own red channel is long saturated, and
//lifting the channels the colour does NOT have is what "hot" looks like - the cluster ripple's lesson.
//Kept well under the red, though: the play camera sees the grid near edge-on, so the beams stack
//additively across the frame, and at 2.5 the whole net bleached WHITE at every pulse peak - a red
//warning that turns white at exactly its loudest moment stops being a red warning (verified in
//screenshots; at 0.9 the peak blooms red-pink and the trough stays pure laser red).
static const float CORE_WHITE = 0.9;

struct LaserVertexInput
{
    float3 Position : POSITION0;    //on the path of the beam or the cone's axis
    float3 Tangent : TEXCOORD0;     //unit, which way the path runs here: the axis the ribbon turns about
    float4 Data : TEXCOORD1;        //(side in {-1,1}, along the whole path in [0,1], half-width here, gain here)
    float3 Fade : TEXCOORD2;        //(fade-in, fade-out) as shares of the path: how soft each end is, and the distance along it in world units
};

struct LaserVertexOutput
{
    float4 Position : SV_POSITION;
    float4 Beam : TEXCOORD0;        //(side x half-width, along, half-width, gain)
    float3 Extra : TEXCOORD1;       //(distance along the path in world units - the wave's coordinate, fade-in, fade-out)
    float3 World : TEXCOORD2;       //the point of the path, world frame: what the spots' tints are measured from
};

LaserVertexOutput LaserVS(LaserVertexInput input)
{
    LaserVertexOutput output;

    float along = input.Data.y;
    float3 pos = input.Position;

    //Billboard about the beam's path, ShotTrail's own trick: the width runs perpendicular to both the
    //path and the view ray, so the beam holds its thickness wherever the lens stands. A bent beam's tangent
    //is the chord of its two neighbours, so the two quads that meet at a row agree on its edge.
    float3 toCam = CameraPosition - pos;
    float3 side = cross(input.Tangent, toCam);
    float sideLen = length(side);
    side = sideLen > 1e-4 ? side / sideLen : float3(0.0, 1.0, 0.0);

    float halfWidth = input.Data.z;
    pos += side * (input.Data.x * halfWidth);

    output.Position = mul(mul(float4(pos, 1.0), View), Projection);

    //The across coordinate goes out multiplied by the half-width and the half-width beside it, and the pixel divides
    //the two: a cone's quad is a trapezoid, and its two triangles interpolating the bare side (-1..1) would disagree
    //along the diagonal - a crease down every cone. Both products are affine over the quad, so the quotient is exact.
    //A beam's half-width is the same at all four corners, and the quotient is the side it always was.
    output.Beam = float4(input.Data.x * halfWidth, along, halfWidth, input.Data.w);
    output.Extra = float3(input.Fade.z, input.Fade.xy);
    output.World = input.Position;

    return output;
}

float4 LaserPS(LaserVertexOutput input) : COLOR
{
    float across = 1.0 - saturate(abs(input.Beam.x / max(input.Beam.z, 1e-4)));   //1 at the core, 0 at the edges
    float profile = across * across;        //soft falloff, ShotTrail's own cross-section

    //Soft at both ends, so a beam dissolves at the grid's edge instead of stopping on a hard rectangle. A beam's
    //fades are short, so the beams read as lasers and the grid's edge still comes out straight; a cone's far end is
    //long, so it dissolves onto the net it lands on rather than stopping in a line across it.
    float along = input.Beam.y;
    float endFade = smoothstep(0.0, input.Extra.y, along) * smoothstep(1.0, 1.0 - input.Extra.z, along);

    float wave = 1.0 - WAVE_DEPTH + WAVE_DEPTH * sin(input.Extra.x * WAVE_FREQUENCY - Time * WAVE_SPEED);

    //The gain: 1 along a beam; along a cone, the same light spread over a widening section, so the brighter the
    //narrower - a pencil as hot as a beam where it leaves the lens, a red haze where it lands.
    float gain = input.Beam.w;

    //The spots (#1355): how hot this point is for the nearest cut, and how blue for the nearest ball falling through
    float hot = 0.0;
    float cool = 0.0;
    [unroll] for (int i = 0; i < MAX_SPOTS; i++)
    {
        float4 spot = Spots[i];
        float d = distance(input.World, spot.xyz);
        float nearHot = saturate(1.0 - d / HOT_REACH);
        float nearCool = saturate(1.0 - d / COOL_REACH);
        hot = max(hot, nearHot * nearHot * saturate(spot.w));
        cool = max(cool, nearCool * nearCool * saturate(-spot.w));
    }

    //The red net's colour here: blue round a falling ball, then hotter round a cut, orange at the edge to yellow-white over it
    float3 tint = lerp(LaserColor, CoolColor, cool);
    tint = lerp(tint, lerp(HotEdgeColor, HotCoreColor, hot), saturate(hot * 1.5));

    //The whole net's blue on a dark net, gathered round the ball that lights it
    float coolLight = CoolIntensity * (COOL_SPREAD + (1.0 - COOL_SPREAD) * cool);

    //No clip. Additive blending makes a zero-alpha pixel free, and a clip on a value scaled by the
    //pulsing intensity would sweep a hard edge in and out across every beam twice a second - the trap
    //ShotTrail.fx documents, made periodic.
    float shape = profile * endFade * wave * gain;
    float a = shape * LaserIntensity;
    float aCool = shape * coolLight;

    //The filament is the profile cubed - narrowed twice more, so the white stays a thread inside a red
    //glow instead of bleaching the whole beam; on a cone it goes with the square of the gain, so it is hot only
    //at the lens.
    float core = profile * profile * profile;

    float3 color = tint * a + CoolColor * aCool
        + CORE_WHITE * (core * endFade * (LaserIntensity + coolLight) * wave * gain * gain);

    return float4(color, a + aCool);
}

technique LaserGrid
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL LaserVS();
        PixelShader = compile PS_SHADERMODEL LaserPS();
    }
};
