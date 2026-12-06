using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Camera;
using Prazsky.Core.Render;

namespace Prazsky.BS3D
{
    //The acid ball in the renderer (#1313): its figures, its draw and its store. Its shader is
    //Shaders/InstancedModel/BallAcid.fxh; its bucket region, the draw walk and the special kinds' shared draw are in
    //BallRenderSet.cs, and its routing in BallDrawFrame.Route.
    public sealed partial class BallRenderSet
    {
        /// <summary>
        /// What an acid's liquid is lit by (#328), and the three figures are chosen the other way round from
        /// the zap's on purpose: an acid is <b>slow</b>. Its own slosh already moves inside the technique, so
        /// what the heartbeat adds here is a swell rather than a flicker — a shallow depth on a beat well under
        /// the cluster's, which is what reads as something oozing rather than something charged.
        /// <para>
        /// The emission itself sits between the bomb's and the zap's: the lit figure is large (the whole lower
        /// half of the ball since #627), and the bomb's own lesson is that what a special is read by at play
        /// distance is the SIZE of the lit figure rather than the amount of light in it — so a large figure
        /// needs less.
        /// </para>
        /// </summary>
        private const float ACID_EMISSION = 0.85f;

        /// <inheritdoc cref="ACID_EMISSION"/>
        private const float ACID_PULSE_DEPTH = 0.35f;

        /// <inheritdoc cref="ACID_EMISSION"/>
        private const float ACID_PULSE_SPEED = 0.8f;

        /// <summary>
        /// The live acids (#328): <see cref="DrawZaps"/> in every structural respect — the region, the per-LOD
        /// calls, the tintless material of its own, and putting the pulse speed back by hand afterwards, which
        /// <see cref="ApplyStyle"/> cannot do. What differs is only the three figures and the technique, and
        /// they are chosen to make this one read as <b>slow</b> beside the zap's flicker.
        /// </summary>
        private void DrawAcids(ICamera camera) =>
            DrawTintlessRegion(camera, ACID_REGION_START, BallShading.Acid, ACID_EMISSION, ACID_PULSE_DEPTH,
                ACID_PULSE_SPEED, BasicEffectParamsProvider.Acid);

        /// <summary>A live acid (#328) — colourless like the three above, and for the same reason.</summary>
        internal void StoreAcid(int lod, in ModelInstance instance) => StoreAt(ACID_REGION_START + lod, instance);
    }
}
