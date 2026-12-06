using Microsoft.Xna.Framework;
using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Camera;
using Prazsky.Core.Render;

namespace Prazsky.BS3D
{
    //The wildcard in the renderer (#1313): its figures, its draw and its store. Its shader is
    //Shaders/InstancedModel/BallWildcard.fxh; its bucket region, the draw walk and the special kinds' shared draw are in
    //BallRenderSet.cs, and its routing in BallDrawFrame.Route.
    public sealed partial class BallRenderSet
    {
        //What a wildcard is crossing between, this frame (#330). Bucket indices rather than BallTypes, since
        //that is what every store below speaks, and zeroes are a valid pair - an unset set draws a wildcard as
        //a plain ball of the first colour rather than as nothing at all.
        private int _wildcardFrom;
        private int _wildcardTo;
        private float _wildcardProgress;
        private bool _wildcardReturning;

        /// <summary>
        /// Tells the set what a <see cref="BallKind.Wildcard"/> is showing this frame — call it once before
        /// <see cref="BeginFrame"/>, off the game's single <see cref="GameObjects.WildcardCycle"/>.
        /// <para>
        /// It is a per-<i>frame</i> value and not a per-instance one deliberately, and that is the same call the
        /// emissive heartbeat made (#252): a property shared by every wildcard in the frame is what makes them
        /// unable to disagree. A caller that never sets it — the Testbed, which has no wildcards — draws one as
        /// an ordinary ball instead of as nothing. <c>returning</c> is <see cref="GameObjects.WildcardCycle.Returning"/>:
        /// every other crossing sweeps the veins back down, so the marble flows on instead of restarting (#821).
        /// </para>
        /// </summary>
        public void SetWildcardCrossing(BallType from, BallType to, float progress, bool returning = false)
        {
            int fromIndex = (int)from - 1;
            int toIndex = (int)to - 1;

            //An out-of-range colour is dropped in silence everywhere else in this file; here it would index a
            //bucket, so it is clamped to a real one instead
            _wildcardFrom = fromIndex >= 0 && fromIndex < TYPE_COUNT ? fromIndex : 0;
            _wildcardTo = toIndex >= 0 && toIndex < TYPE_COUNT ? toIndex : 0;
            _wildcardProgress = MathHelper.Clamp(progress, 0f, 1f);
            _wildcardReturning = returning;
        }

        /// <summary>
        /// The wildcards (#632), live and still, in their own technique: the colour the shared cycle is leaving
        /// as the draw's tint and material, the one it is going to as <see cref="InstancedModelRenderer.PatternSecondaryColor"/>,
        /// and the progress between them. The style's emission is left as it is - a wildcard glows like the
        /// balls it is loaded among - and the still half takes the still plane's figures (#252, #395).
        /// </summary>
        private void DrawWildcards(ICamera camera)
        {
            bool any = false;
            for (int i = WILDCARD_REGION_START; i < WILDCARD_REGION_START + 2 * LodCount && !any; i++) any = _counts[i] > 0;
            if (!any) return;

            BallType from = (BallType)(_wildcardFrom + 1);
            BallType to = (BallType)(_wildcardTo + 1);
            Vector3 toTint = BasicEffectParamsProvider.GetDiffuseTintByType(to);

            for (int half = 0; half < 2; half++)
            {
                bool still = half == 1;

                for (int lod = 0; lod < LodCount; lod++)
                {
                    int bucketIndex = WILDCARD_REGION_START + (still ? LodCount : 0) + lod;
                    int count = _counts[bucketIndex];
                    if (count == 0) continue;

                    InstancedModelRenderer renderer = _renderers[lod];
                    renderer.Shading = BallShading.Wildcard;
                    renderer.PatternSecondaryColor = toTint;
                    renderer.WildcardProgress = _wildcardProgress;
                    renderer.WildcardReturning = _wildcardReturning;
                    renderer.PulseDepth = still ? 0f : _pulseDepth;
                    renderer.StillEmission = still ? 1f - _pulseDepth : 1f;

                    DrawnCount += count;
                    _lodTotals[lod] += count;

                    renderer.Draw(camera, _buckets[bucketIndex], count,
                        BasicEffectParamsProvider.GetEffectByType(from),
                        BasicEffectParamsProvider.GetDiffuseTintByType(from));
                }
            }

            //Nothing else states these two per draw: the still plane's figure and the vinyl's white gores would
            //otherwise be what the next draw inherits.
            for (int lod = 0; lod < LodCount; lod++)
            {
                _renderers[lod].StillEmission = 1f;
                _renderers[lod].PatternSecondaryColor = Vector3.One;
            }

            ApplyStyle();
        }

        /// <summary>
        /// A wildcard, mid-crossing between two colours (#330) — the whole of how one is drawn, in one place, so
        /// the queue in the bore, the round at the muzzle, the aim ghost and the ball in flight cannot each
        /// grow their own version of it.
        /// <para>
        /// It is the transmute's cross-fade with no end: the colour it is going to at <c>-d</c> and the one it
        /// is leaving at <c>+d</c>, which partitions the sphere's pixels between the two draws exactly (see
        /// <see cref="BallDrawFrame.Route"/> for the sign contract). The crossing is <b>the game's, not the
        /// ball's</b> — it comes from <see cref="SetWildcardCrossing"/> once a frame — so every wildcard on
        /// screen shows the same colour at the same instant.
        /// </para>
        /// </summary>
        /// <para>
        /// <b>Since #632 it is one draw in a technique of its own</b>, not the two dithered ones this said: the
        /// crossing is a marble in <c>InstancedModelWildcard</c> (see <see cref="DrawWildcards"/>), and the
        /// instance keeps its OWN dissolve, so a wildcard ghost dithers like any ghost.
        /// </para>
        internal void StoreWildcardCrossing(int lod, in ModelInstance instance, bool still) =>
            StoreAt(WILDCARD_REGION_START + (still ? LodCount : 0) + lod, instance);
    }
}
