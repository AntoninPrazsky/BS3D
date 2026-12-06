using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Camera;
using Prazsky.Core.Render;

namespace Prazsky.BS3D
{
    //The frozen ball in the renderer (#1313): its figures, its draw and its store. Its shader is
    //Shaders/InstancedModel/BallFrozen.fxh; its bucket region, the draw walk and the special kinds' shared draw are in
    //BallRenderSet.cs, and its routing in BallDrawFrame.Route.
    public sealed partial class BallRenderSet
    {
        /// <summary>
        /// What the colour trapped inside a block of ice radiates (#329), and the three figures are the
        /// <b>quietest</b> set on this list on purpose. A frozen ball is the one special that is not doing
        /// anything: a bomb, a zap and an acid each say "a landing beside me sets this off", so their figures
        /// are lit and moving, while this one says "not yet" and has to say it without competing with them for
        /// the eye. What names it at any distance is its SHAPE — the only ball in the game with flat faces —
        /// and the light is there only to carry the colour out through the frost.
        /// <para>
        /// The beat is the <b>cluster's own</b> speed and a shallow depth: a frozen ball breathes with the
        /// lattice it is standing in rather than against it, which is the visible half of the ruling that it is
        /// an ordinary ball waiting behind glass rather than a device.
        /// </para>
        /// </summary>
        private const float FROZEN_EMISSION = 0.42f;

        /// <inheritdoc cref="FROZEN_EMISSION"/>
        private const float FROZEN_PULSE_DEPTH = 0.22f;

        /// <summary>
        /// The frozen balls (#329): one instanced call per <b>colour</b> and LOD that has any, drawn as a
        /// rounded block of ice with that colour sealed inside it, whatever the level's balls are made of.
        /// <para>
        /// <b>It is <see cref="DrawRocks"/> with the tint put back</b>, and that one line is the whole
        /// difference between this and the five special draws above it. They pass <c>null</c> for the tint
        /// because a special wearing one of the thirteen is a lie the player acts on; this one passes the
        /// colour, because the colour is what it is saying. That is why it walks a plane of buckets rather than
        /// a region of four — see <see cref="FROZEN_REGION_START"/> — and it is otherwise
        /// <see cref="DrawPlane"/>'s loop with a technique of its own around it.
        /// </para>
        /// <para>
        /// <b>The material is the COLOUR's</b> (<c>GetEffectByType</c>), not a frozen material of its own, and
        /// that is the same decision once more: the effect params carry the ambient, which is the whole of a
        /// ball's unlit side, and a frozen red ball's unlit side should be a dark red rather than a neutral
        /// grey. The ice is what the technique does with it.
        /// </para>
        /// <para>
        /// The pulse SPEED is left alone here where the bomb, the zap and the acid all have to put it back:
        /// this kind breathes at the cluster's own rate on purpose (see <see cref="FROZEN_EMISSION"/>), so
        /// there is nothing for <see cref="ApplyStyle"/> not to restore.
        /// </para>
        /// </summary>
        private void DrawFrozen(ICamera camera)
        {
            bool any = false;
            for (int i = FROZEN_REGION_START; i < FROZEN_REGION_START + STILL_PLANE_STRIDE && !any; i++)
                any = _counts[i] > 0;

            //A field with no ice in it — every level shipped today — never touches a renderer for this at all.
            if (!any) return;

            for (int lod = 0; lod < LodCount; lod++)
            {
                InstancedModelRenderer renderer = _renderers[lod];

                renderer.Shading = BallShading.Frozen;
                renderer.EmissiveStrength = FROZEN_EMISSION;
                renderer.PulseDepth = FROZEN_PULSE_DEPTH;
            }

            for (int typeIndex = 0; typeIndex < TYPE_COUNT; typeIndex++)
                for (int lod = 0; lod < LodCount; lod++)
                {
                    int bucketIndex = FROZEN_REGION_START + typeIndex * LodCount + lod;
                    int count = _counts[bucketIndex];
                    if (count == 0) continue;

                    DrawnCount += count;
                    _lodTotals[lod] += count;

                    BallType type = (BallType)(typeIndex + 1);

                    _renderers[lod].Draw(camera, _buckets[bucketIndex], count,
                        BasicEffectParamsProvider.GetEffectByType(type),
                        BasicEffectParamsProvider.GetDiffuseTintByType(type));
                }

            ApplyStyle();
        }

        /// <summary>
        /// The frozen plane (#329) — the one special store that takes a <c>typeIndex</c>, because a block of
        /// ice is drawn in the colour it has sealed inside it. See <see cref="FROZEN_REGION_START"/>.
        /// </summary>
        internal void StoreFrozen(int typeIndex, int lod, in ModelInstance instance) =>
            StoreAt(FROZEN_REGION_START + typeIndex * LodCount + lod, instance);
    }
}
