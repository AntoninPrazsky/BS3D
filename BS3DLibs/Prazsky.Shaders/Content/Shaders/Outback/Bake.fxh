//Outback.fx's bakes (#1317): the formations' shapes and slopes (#1227), and the heights and the sun (#967), each with
//its technique.

//--- The bake of the shapes (#1227) ----------------------------------------------------------------------
//One quad a footprint into its tile of the atlas, the instance its mesh is drawn by: see RockShapes.
struct ShapeBakeOutput
{
    float4 Position : SV_POSITION;
    float2 World : TEXCOORD0;
};

ShapeBakeOutput OutbackShapeBakeVS(float2 corner : POSITION0, float4 placement : TEXCOORD1, float4 size : TEXCOORD2,
    float4 formation : TEXCOORD3, float4 tile : TEXCOORD4)
{
    //The whole tile, its gutter included: there the disc goes on a little past its own edge, as the land does
    float2 disc = corner * (tile.z / (tile.z - RockShapesTexel));
    float2 along = placement.zw;
    float2 at = tile.xy + corner * tile.z;

    ShapeBakeOutput output;
    output.World = placement.xy + along * (disc.x * size.x) + float2(-along.y, along.x) * (disc.y * size.y);
    output.Position = float4(at.x * 2.0 - 1.0, 1.0 - at.y * 2.0, 0.0, 1.0);

    return output;
}

//What the rock is dressed by, the atlas' blue and alpha
float4 OutbackShapeBakePS(ShapeBakeOutput input) : COLOR
{
    RockPoint rock = OutbackHeight(input.World).Rock;
    float mask = smoothstep(0.03, 0.30, rock.Shape);

    return float4(0.0, 0.0, rock.Rib, mask < 1.0 ? mask : 1.0 + rock.Body);
}

//The land's slope along one axis of the world (BakeAxis, SHAPE_SPAN long), the atlas' red and then its green. ⚠ A draw of its own for each:
//OpenGL ES gives a program 32 registers, and the land at two points is all that goes into them
float2 BakeAxis;

float4 OutbackShapeSlopePS(ShapeBakeOutput input) : COLOR
{
    float ahead = OutbackHeight(input.World + BakeAxis).Height;

    return (ahead - OutbackHeight(input.World - BakeAxis).Height) / (2.0 * SHAPE_SPAN);
}

technique OutbackShapeBake
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL OutbackShapeBakeVS();
        PixelShader = compile PS_SHADERMODEL OutbackShapeBakePS();
    }
};

technique OutbackShapeSlope
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL OutbackShapeBakeVS();
        PixelShader = compile PS_SHADERMODEL OutbackShapeSlopePS();
    }
};

//--- The bake of the sun (#967) -------------------------------------------------------------------------
//Two passes over a square of the world round the arena, once per sun. The first lays down how high the land stands over the
//plain's level (OutbackHeights); the second walks a ray from each texel towards the sun over that, and what comes back is how
//much of the sun reaches it, soft at the edge (the clearance angle over the distance, the usual soft-shadow march). The marched
//distances crowd near the start, where the land's own relief decides; the walk ends where the ray clears the
//tallest thing the lattices can raise, or BAKE_MAX_REACH. (The ray walked the height field itself until #1227: forty-nine
//evaluations of the land a texel, and more registers than OpenGL ES has.)
#define BAKE_STEPS 48
#define BAKE_MAX_REACH 640.0
#define BAKE_LIFT 0.3
#define BAKE_SOFTNESS 22.0

texture LandHeights;
sampler LandHeightsSampler = sampler_state
{
    Texture = <LandHeights>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = NONE;
    AddressU = Clamp;
    AddressV = Clamp;
};

//Over the plain's level, where a half float is finest (0.03 at a crown)
float BakedHeight(float2 p)
{
    return tex2Dlod(LandHeightsSampler, float4((p - BakeArea.xy) / BakeArea.z, 0.0, 0.0)).r;
}

float4 OutbackSunBakeVS(float4 position : POSITION0) : SV_POSITION
{
    return position;
}

float4 OutbackHeightsPS(float4 screen : SV_POSITION) : COLOR
{
    float height = OutbackHeight(BakeArea.xy + screen.xy * BakeArea.w * BakeArea.z).Height - OutbackLevelY;

    return float4(height, height, height, 1.0);
}

float4 OutbackSunBakePS(float4 screen : SV_POSITION) : COLOR
{
    float2 uv = screen.xy * BakeArea.w;
    float2 p = BakeArea.xy + uv * BakeArea.z;
    float start = BakedHeight(p) + BAKE_LIFT;

    float across = max(length(BakeSun.xz), 1e-3);
    float2 toward = BakeSun.xz / across;
    float rise = BakeSun.y / across;

    float top = PlainRelief + RockHeight * max(ClusterHeight, ROCK_TALLEST) + OutcropHeight;
    float reach = clamp((top - start) / max(rise, 0.05), 1.0, BAKE_MAX_REACH);

    float lit = 1.0;

    [loop]
    for (int i = 1; i <= BAKE_STEPS; i++)
    {
        float s = reach * pow(i / (float)BAKE_STEPS, 1.6);
        float clearance = start + rise * s - BakedHeight(p + toward * s);

        lit = min(lit, saturate(BAKE_SOFTNESS * clearance / s));
    }

    return float4(lit, lit, lit, 1.0);
}

technique OutbackHeights
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL OutbackSunBakeVS();
        PixelShader = compile PS_SHADERMODEL OutbackHeightsPS();
    }
};

technique OutbackSunBake
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL OutbackSunBakeVS();
        PixelShader = compile PS_SHADERMODEL OutbackSunBakePS();
    }
};
