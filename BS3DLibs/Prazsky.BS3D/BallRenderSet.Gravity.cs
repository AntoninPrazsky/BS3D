using Prazsky.Core.Camera;
using Prazsky.Core.Render;

namespace Prazsky.BS3D
{
    //The gravity ball in the renderer (#1313): its figures, its draw and its store. Its shader is
    //Shaders/InstancedModel/BallGravity.fxh; its bucket region, the draw walk and the special kinds' shared draw are in
    //BallRenderSet.cs, and its routing in BallDrawFrame.Route.
    public sealed partial class BallRenderSet
    {
        /// <summary>
        /// What a well's shell radiates (#332), and the three figures are chosen so the ball still breathes
        /// with the cluster while its own figure moves independently. The swirl (rings until #630) travels on
        /// <c>PulseTime</c> inside the technique; what the heartbeat adds is only the ball's colour
        /// swelling like every other ball's, which is what keeps a well legible as a ball of that colour —
        /// and the colour is the shot that removes it.
        /// <para>
        /// A shade slower than the cluster's, deliberately: heavy things move slowly, and it is the one figure
        /// on this list whose message is a steady state rather than a warning.
        /// </para>
        /// </summary>
        private const float GRAVITY_EMISSION = 0.55f;

        /// <inheritdoc cref="GRAVITY_EMISSION"/>
        private const float GRAVITY_PULSE_DEPTH = 0.30f;

        /// <inheritdoc cref="GRAVITY_EMISSION"/>
        private const float GRAVITY_PULSE_SPEED = 0.7f;

        /// <summary>
        /// The gravity wells (#332): <see cref="DrawInfectious"/> in every structural respect — a colour
        /// plane, the per-type tint, the type's own material, the pulse speed put back by hand — with its own
        /// technique and its own figure. What differs is only what the figure says, and it has one job: to be
        /// the reason a curved shot is not a mystery. See <c>GravityPS</c>.
        /// </summary>
        private void DrawGravity(ICamera camera) =>
            DrawTintedPlane(camera, GRAVITY_REGION_START, BallShading.Gravity, GRAVITY_EMISSION, GRAVITY_PULSE_DEPTH,
                GRAVITY_PULSE_SPEED);

        /// <summary>The gravity plane (#332) — the third store that takes a <c>typeIndex</c>, and for the same
        /// reason the other two do. See <see cref="GRAVITY_REGION_START"/>.</summary>
        internal void StoreGravity(int typeIndex, int lod, in ModelInstance instance) =>
            StoreAt(GRAVITY_REGION_START + typeIndex * LodCount + lod, instance);
    }
}
