using Prazsky.Core.Camera;
using Prazsky.Core.Render;
using Prazsky.Core.Tools;

namespace Prazsky.BS3D
{
    //The heavy ball in the renderer (#1313): its figures, its draw and its store. Its shader is
    //Shaders/InstancedModel/BallHeavy.fxh; its bucket region, the draw walk and the special kinds' shared draw are in
    //BallRenderSet.cs, and its routing in BallDrawFrame.Route.
    public sealed partial class BallRenderSet
    {
        /// <summary>
        /// What a heavy ball does with the two animation channels (#333), and it is the <b>one kind here that
        /// asks for less of both</b> rather than more.
        /// <para>
        /// Its technique emits nothing of its own — see <see cref="BallShading.Heavy"/> — so what these three
        /// figures control is only the cluster's heartbeat riding a matte, patch-painted casting (#631). The emission is the
        /// lowest on this list because a casting is not lit from within, and half of even that is spent so the
        /// ball still breathes with its neighbours instead of standing outside them the way a rock does.
        /// </para>
        /// <para>
        /// <b>The speed is the reading, and it is the rock's own argument used from the other end</b>: motion
        /// is the first thing the eye picks up, the rock is legible by being the one ball that does not breathe
        /// at all, and this one is legible by breathing <i>slower and deeper</i> than the cluster it hangs in —
        /// half the pack's rate, which is a thing straining under its own weight rather than a thing at rest.
        /// The depth is what keeps that visible at half the rate: a slow shallow beat is not a beat, it is a
        /// ball that looks unlit.
        /// </para>
        /// </summary>
        private const float HEAVY_EMISSION = 0.35f;

        /// <inheritdoc cref="HEAVY_EMISSION"/>
        private const float HEAVY_PULSE_DEPTH = 0.42f;

        /// <inheritdoc cref="HEAVY_EMISSION"/>
        private const float HEAVY_PULSE_SPEED = PULSE_BEATS_PER_SECOND * Constants.HALF;

        /// <summary>
        /// The heavy balls (#333): <see cref="DrawGravity"/> in every structural respect — a colour plane, the
        /// per-type tint, the type's own material, the pulse speed put back by hand — with its own technique
        /// and its own pair of animation figures. What differs is what those figures say, and here they say it
        /// by asking for <i>less</i>: see <see cref="HEAVY_EMISSION"/>.
        /// </summary>
        private void DrawHeavy(ICamera camera) =>
            DrawTintedPlane(camera, HEAVY_REGION_START, BallShading.Heavy, HEAVY_EMISSION, HEAVY_PULSE_DEPTH,
                HEAVY_PULSE_SPEED);

        /// <summary>The heavy plane (#333) — the fourth store that takes a <c>typeIndex</c>, and for the same
        /// reason the other three do. See <see cref="HEAVY_REGION_START"/>.</summary>
        internal void StoreHeavy(int typeIndex, int lod, in ModelInstance instance) =>
            StoreAt(HEAVY_REGION_START + typeIndex * LodCount + lod, instance);
    }
}
