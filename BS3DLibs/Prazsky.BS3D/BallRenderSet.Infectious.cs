using Prazsky.Core.Camera;
using Prazsky.Core.Render;

namespace Prazsky.BS3D
{
    //The infectious ball in the renderer (#1313): its figures, its draw and its store. Its shader is
    //Shaders/InstancedModel/BallInfectious.fxh; its bucket region, the draw walk and the special kinds' shared draw are in
    //BallRenderSet.cs, and its routing in BallDrawFrame.Route.
    public sealed partial class BallRenderSet
    {
        /// <summary>
        /// What the slime on a sick ball is lit by (#331), and the three figures are the frozen ball's read the
        /// other way round on purpose. Ice says <i>not yet</i> and must not compete for the eye; slime says
        /// <b>hurry</b>, and it is the one thing on the field with a deadline attached — every shot the player
        /// spends elsewhere costs a ball permanently. So it is the brightest and the fastest of the six.
        /// <para>
        /// The beat is faster than the cluster's and shallow enough not to strobe: what it has to read as is a
        /// pulse in something living, which is the bomb's charge tuned for a body rather than for a seam. It is
        /// well under the zap's 3.1, which is a bad fluorescent tube by design and would say "electrical"
        /// rather than "alive".
        /// </para>
        /// </summary>
        private const float INFECTIOUS_EMISSION = 0.95f;

        /// <inheritdoc cref="INFECTIOUS_EMISSION"/>
        private const float INFECTIOUS_PULSE_DEPTH = 0.45f;

        /// <inheritdoc cref="INFECTIOUS_EMISSION"/>
        private const float INFECTIOUS_PULSE_SPEED = 1.9f;

        /// <summary>
        /// The sick balls (#331): <see cref="DrawFrozen"/> in every structural respect — a colour plane, the
        /// per-type tint, the type's own material — with its own technique and its own three figures, and one
        /// thing neither of them shares. It puts the pulse <b>speed</b> back by hand afterwards, which is the
        /// one thing <see cref="ApplyStyle"/> cannot do: a cluster left running at
        /// <see cref="INFECTIOUS_PULSE_SPEED"/> would breathe on the infection's clock, and the bomb's and the
        /// zap's draws record what that looks like.
        /// </summary>
        private void DrawInfectious(ICamera camera) =>
            DrawTintedPlane(camera, INFECTIOUS_REGION_START, BallShading.Infectious, INFECTIOUS_EMISSION, INFECTIOUS_PULSE_DEPTH,
                INFECTIOUS_PULSE_SPEED);

        /// <summary>
        /// The infectious plane (#331) — the second store that takes a <c>typeIndex</c>, because a sick ball is
        /// an ordinary ball of its colour and the player has to be able to aim at that colour. See
        /// <see cref="INFECTIOUS_REGION_START"/>.
        /// </summary>
        internal void StoreInfectious(int typeIndex, int lod, in ModelInstance instance) =>
            StoreAt(INFECTIOUS_REGION_START + typeIndex * LodCount + lod, instance);
    }
}
