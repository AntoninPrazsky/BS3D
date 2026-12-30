//AN OBJECT'S NORMAL INTO THE WORLD, by the COFACTOR of the instance matrix's 3x3 (its rows r0, r1 and r2) rather than by the
//matrix itself (#569): the two agree for a rotation and a uniform scale, which is all most instances carry, but a normal pushed
//through a non-uniform scale leans towards the stretched axis. The shot in flight is stretched along its path
//(BallRenderSet.StretchAlong, up to 1.5x: 22 degrees off at the full stretch) and a building's box is scaled per axis; of the
//planting a stone seated on a slope is grown taller alone (GroundSettling.SeatStone, #1454; Palm.fx draws such stones too, the
//tropical waterline's rocks), the volcano's spatter cones (up to 22 degrees off) and the polar camp's drifts are scaled per
//axis, and the forest's roots are sheared along the floor (RootFoot.Stand). The cofactor is the inverse transpose times the
//determinant, and the result is normalised, so only the determinant's SIGN survives - and it is put back, so a mirrored
//instance (negative determinant) is not turned inside out. Three cross products a vertex. GamePi's PotatoModel.fx compiles apart from these and keeps its own.
float3 CofactorNormal(float3 n, float3 r0, float3 r1, float3 r2)
{
    float3 c0 = cross(r1, r2);
    float3 normal = n.x * c0 + n.y * cross(r2, r0) + n.z * cross(r0, r1);
    return normalize(dot(r0, c0) < 0.0 ? -normal : normal);
}
