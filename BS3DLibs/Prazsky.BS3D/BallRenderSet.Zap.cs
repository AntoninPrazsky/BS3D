using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Camera;
using Prazsky.Core.Render;

namespace Prazsky.BS3D
{
    //The zap in the renderer (#1313): its figures, its draw and its store. Its shader is
    //Shaders/InstancedModel/BallZap.fxh; its bucket region, the draw walk and the special kinds' shared draw are in
    //BallRenderSet.cs, and its routing in BallDrawFrame.Route.
    public sealed partial class BallRenderSet
    {
        /// <summary>
        /// What a zap is drawn with (#327), and the three figures are chosen <b>against the bomb's</b> rather
        /// than from scratch: the two dark specials have to be told apart at a glance, or a player cannot know
        /// what landing beside one will do.
        /// <para>
        /// The bomb throbs — slow, deep and even, a thing charging. A zap <b>flickers</b>: fast and shallow,
        /// which is what an arc does and what the eye reads as electrical rather than as alive. That is the
        /// opposite corner of the same two dials, so the pair is legible without either of them being loud.
        /// </para>
        /// <para>
        /// ⚠ <b>Fast is right here and was wrong for the bomb</b>, and the difference is worth stating because
        /// <see cref="BOMB_PULSE_SPEED"/>'s own note argues the other way. <c>Heartbeat</c>'s lit window is a
        /// fixed fraction of its cycle, so speeding it up shortens each flash — which ruined the bomb, whose
        /// read IS the flash. A zap's read is the arc figure drawn on the shell, which the shader keeps lit on
        /// a floor of its own; what the beat adds here is jitter on top of something already visible, and
        /// jitter is supposed to be brief.
        /// </para>
        /// </summary>
        private const float ZAP_EMISSION = 1.1f;

        /// <inheritdoc cref="ZAP_EMISSION"/>
        private const float ZAP_PULSE_DEPTH = 0.55f;

        /// <inheritdoc cref="ZAP_EMISSION"/>
        private const float ZAP_PULSE_SPEED = 3.1f;

        /// <summary>
        /// The live zaps (#327): <see cref="DrawBombs"/> with its own technique and its own three figures.
        /// Everything structural about it is that method's — the region, the per-LOD calls, the tintless
        /// material, and above all putting the pulse SPEED back by hand afterwards, which is the one thing
        /// <see cref="ApplyStyle"/> cannot do and which a zap needs even more than a bomb does: at
        /// <see cref="ZAP_PULSE_SPEED"/> a cluster left on it would flicker like a bad fluorescent tube.
        /// </summary>
        private void DrawZaps(ICamera camera) =>
            DrawTintlessRegion(camera, ZAP_REGION_START, BallShading.Zap, ZAP_EMISSION, ZAP_PULSE_DEPTH,
                ZAP_PULSE_SPEED, BasicEffectParamsProvider.Zap);

        /// <summary>A live zap (#327) — colourless like the three above, and for the same reason.</summary>
        internal void StoreZap(int lod, in ModelInstance instance) => StoreAt(ZAP_REGION_START + lod, instance);
    }
}
