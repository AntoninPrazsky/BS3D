using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Camera;
using Prazsky.Core.Render;

namespace Prazsky.BS3D
{
    //The bomb in the renderer (#1313): its figures, its draw and its store. Its shader is
    //Shaders/InstancedModel/BallBomb.fxh; its bucket region, the draw walk and the special kinds' shared draw are in
    //BallRenderSet.cs, and its routing in BallDrawFrame.Route.
    public sealed partial class BallRenderSet
    {
        /// <summary>
        /// What a bomb is drawn with (#326): a fast, deep heartbeat against a cluster resting at
        /// <see cref="PULSE_DEPTH_RESTING"/> and <see cref="PULSE_BEATS_PER_SECOND"/>, at an emission the
        /// shader multiplies by the <i>seam mask</i> rather than by the whole ball — what beats is the light
        /// coming out of the casing's joins, so most of the surface pays none of this and the ball throbs
        /// instead of strobing.
        /// <para>
        /// <b>⚠ These three were written as "the armed read" and that was half wrong.</b> The argument was the
        /// stone's own finding turned round — a rock is named across a whole field by being the one ball that
        /// does not breathe, so a bomb would be named by breathing hardest — and what it missed is that the
        /// beat has nothing to ride on unless the FIGURE it lights is big enough to see. The owner looked at
        /// the shipped version and named it exactly: the red lines were too narrow, so the bomb did not read
        /// as one from a distance and the blinking could not be seen at all. What fixed it was the groove
        /// width, the band limit and the beat's <i>speed</i> — see the technique's header in
        /// <c>InstancedModel.fx</c> — rather than any of these three.
        /// </para>
        /// <para>
        /// Measured after, at the stand-off a level is played from, eight captures across one cycle: the
        /// casing runs <b>106 to 151</b> codes of red, a 1.43× swing that several of the eight caught. Before,
        /// the same sampling caught the flash once in six.
        /// </para>
        /// <para>
        /// <b>#341 recoloured the charge from orange to red and deliberately left this alone.</b> Dropping the
        /// green costs about a third of the charge's <i>luminance</i>, so this constant is the obvious place to
        /// hand it back — and measuring says there is nothing to hand back: the casing's red channel, which is
        /// the one the bomb is read by, is identical before and after at both ends of the beat. See
        /// <c>BombRestingGlow</c> in the shader for that measurement.
        /// </para>
        /// </summary>
        private const float BOMB_EMISSION = 1.25f;

        /// <summary>
        /// How much of the <c>BallEmission</c> term (InstancedModel.fx) swings with the beat. <b>All of it</b>, and the
        /// resting light the bomb needs is <i>not</i> here — it is <c>BombRestingGlow</c> in the shader, added
        /// beside this. Two measured findings put it there, and both were invisible to reasoning.
        /// <para>
        /// <b>1. At depth 1.0 there is no resting term at all.</b> The identity is
        /// <c>(1 − depth)·occlusion² + depth·beat</c>, and <c>Heartbeat</c> is a lub-dub — two narrow
        /// gaussians and then a long rest — so at <see cref="BOMB_PULSE_SPEED"/> the lit window is about 30 ms
        /// of a 385 ms cycle. Measured on <c>Bombs.json</c> through the game camera, six captures at arbitrary
        /// phases: <b>five read the bomb at R−B 1.9, dead black, and one at 10</b>. A ball that is a black
        /// sphere five frames in six does not read as armed; it reads as an 8-ball that occasionally flickers.
        /// </para>
        /// <para>
        /// <b>2. Turning the depth down to 0.6 did not fix it, and that is the finding worth keeping.</b> The
        /// six captures came back <i>unchanged</i> — five at 1.9 again. The resting half of that identity is
        /// multiplied by <b>occlusion squared</b>, which is #303's burial rule: a light buried in the pile is
        /// deliberately dimmed, so the whole cluster is not sitting on an emissive floor no ambient occlusion
        /// can take it below. That rule is right, and it is the exact opposite of what a bomb needs — a bomb
        /// inside a pile is the one that most has to be seen. So no value of this constant could have worked,
        /// and the floor had to be a term the occlusion does not reach.
        /// </para>
        /// <para>
        /// It is left at 1.0 deliberately: the beat rides unoccluded, which is what makes it legible in the
        /// cluster's interior, and it is now purely a beat on top of a floor that is always lit.
        /// </para>
        /// </summary>
        private const float BOMB_PULSE_DEPTH = 1f;

        /// <summary>
        /// How fast the charge blinks. <b>SLOWER than the cluster's own <see cref="PULSE_BEATS_PER_SECOND"/>,
        /// which is the opposite of what this started at</b> — it was 2.6, on the reasoning that a bomb should
        /// be the fastest thing in the frame, and that made the blink harder to see rather than easier.
        /// <para>
        /// <c>Heartbeat</c> is a lub-dub whose lit window is fixed as a FRACTION of its cycle — about a
        /// thirteenth — so speeding it up does not blink more, it blinks <i>shorter</i>. At 2.6 the flash was
        /// some 30 ms, which is near the floor of what a player registers at all: measured on the widened
        /// casing over six captures at six phases, one sample in six caught it, and the owner's own report was
        /// that the red blinking could not be seen. At 0.5 the same fraction is about 150 ms — a slow,
        /// unmistakable throb — and it is still nothing like the cluster's rhythm, which is what has to be
        /// true for it to read as the odd one out.
        /// </para>
        /// <para>
        /// ⚠ The duty cycle is unchanged by this and so the statistics are too: a random capture still catches
        /// the flash about one time in twelve, and that is a fact about <c>Heartbeat</c>'s shape rather than
        /// about this constant. What changed is the only thing that matters here, which is how long each blink
        /// lasts for the eye watching it. There is no measurement in this file for that; it was judged.
        /// </para>
        /// </summary>
        private const float BOMB_PULSE_SPEED = 0.5f;

        /// <summary>
        /// The live bombs (#326): one instanced call per LOD that has any, drawn as a dark ribbed casing with
        /// a charge burning in its seams — whatever the level's balls are made of, on the rock's argument
        /// exactly.
        /// <para>
        /// <b>The three uniforms it pushes are why this cannot travel on an instance</b> — emission, depth and
        /// speed are per-renderer, which is the still plane's argument (#252) for the third time. What they
        /// buy is measured on <see cref="BOMB_EMISSION"/>: a bomb is unmistakable close up and its beat is
        /// very nearly invisible at the stand-off a level is played from, which is the open half of #326.
        /// </para>
        /// <para>
        /// <b>⚠ It puts the pulse SPEED back by hand, and that is the one thing <see cref="ApplyStyle"/> cannot
        /// do for it.</b> Depth is restored for free — <see cref="DrawPlane"/> states it on every ordinary
        /// draw, which is the discipline this file keeps — but the speed is set once when the renderers are
        /// built and nothing states it per frame, so a bomb left in it would put the whole cluster on the
        /// bomb's heartbeat for the rest of the frame. Restored here rather than by teaching
        /// <c>DrawPlane</c> to state it, because that method returns early when nothing is loaded and so
        /// cannot be relied on to restore anything.
        /// </para>
        /// </summary>
        private void DrawBombs(ICamera camera) =>
            DrawTintlessRegion(camera, BOMB_REGION_START, BallShading.Bomb, BOMB_EMISSION, BOMB_PULSE_DEPTH,
                BOMB_PULSE_SPEED, BasicEffectParamsProvider.Bomb);

        /// <summary>A live bomb (#326) — colourless like the two above, and for the same reason.</summary>
        internal void StoreBomb(int lod, in ModelInstance instance) => StoreAt(BOMB_REGION_START + lod, instance);
    }
}
