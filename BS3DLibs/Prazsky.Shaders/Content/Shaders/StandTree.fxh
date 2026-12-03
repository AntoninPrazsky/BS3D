//A tree of a far stand: one instanced mesh in units of its own (StandSpruceMesh, StandBroadleafMesh), placed in the proportions
//of the planted wood's variant its instance stands for (StandTree.cs). The aurora's stand and the daytime forest's are placed by
//this one copy; what they are lit by and recede into is each scene's own.
struct StandVertexInput
{
    float3 Position : POSITION0;     //x and z in crown radii from the axis (y is the authored tree's, for the tools)
    float3 Normal : NORMAL0;
    float4 Material : TEXCOORD0;     //-1 bark, 0 leaves to 1 what lies on them; the light that gets to it; the share of the crown's
                                     //height it belongs to, or below 0 the trunk's; and how far above that it stands, in crown radii
};

struct StandInstanceInput
{
    float4 Place : TEXCOORD1;        //foot in world, and the trunk's height
    float4 Shape : TEXCOORD2;        //the crown's height, its radius, the leaves' tint, and how far its planted tree has arrived
    float4 Stance : TEXCOORD3;       //yaw (sin, cos), and how far it leans over a unit of height (x, z)
};

//Where a vertex stands in the world; `drawn` 0 gathers the whole tree into its foot, no triangle to draw
float3 StandTreePosition(StandVertexInput input, StandInstanceInput instance, float drawn)
{
    float s = instance.Stance.x, c = instance.Stance.y;
    float share = input.Material.z;
    float3 local = float3(input.Position.x, input.Material.w, input.Position.z) * instance.Shape.y;
    local.y += instance.Place.w * (1.0 + min(share, 0.0)) + instance.Shape.x * max(share, 0.0);
    local *= drawn;

    return float3(local.x * c - local.z * s + local.y * instance.Stance.z, local.y, local.x * s + local.z * c + local.y * instance.Stance.w)
        + instance.Place.xyz;
}

float3 StandTreeNormal(float3 normal, StandInstanceInput instance)
{
    float s = instance.Stance.x, c = instance.Stance.y;
    return float3(normal.x * c - normal.z * s, normal.y, normal.x * s + normal.z * c);
}
