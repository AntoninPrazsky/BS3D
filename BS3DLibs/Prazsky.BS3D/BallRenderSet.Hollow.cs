using Microsoft.Xna.Framework.Graphics;
using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Camera;
using Prazsky.Core.Render;

namespace Prazsky.BS3D
{
    //The clear glass ball (BallKind.Transparent) in the renderer (#1313): its figures, its draw and its store. Its shader is
    //Shaders/InstancedModel/BallHollow.fxh; its bucket region, the draw walk and the special kinds' shared draw are in
    //BallRenderSet.cs, and its routing in BallDrawFrame.Route.
    public sealed partial class BallRenderSet
    {
        /// <summary>
        /// How much of the picture behind it a clear ball takes away face-on (#325), against the dyed film's
        /// <see cref="BUBBLE_BODY_OPACITY"/>. <b>Lower, and that is the whole read of this kind</b>: a bubble is
        /// a coloured thing you can see through and this is a thing that is not there — what names it is the
        /// rim, the highlight and the seam, with as close to nothing as possible in between.
        /// <para>
        /// Not zero, though, and the reason is the same one that gave the rock its emission: the player looks
        /// <i>up</i> at the cluster, and a shell with no body at all against a bright dome is an invisible ball
        /// the shot lands beside for no reason the player can see. This is the floor at which the sphere still
        /// reads as an object from the island.
        /// </para>
        /// </summary>
        private const float HOLLOW_BODY_OPACITY = 0.06f;

        /// <summary>
        /// What clear glass radiates: nearly nothing, and <b>white rather than a colour</b>, since it has none.
        /// It is drawn at <c>PulseDepth</c> zero like the rock, so this is a steady floor and not a beat — but
        /// where the rock's figure is that it does not breathe, this one's is that it barely is. A glass ball
        /// that glowed would be announcing a colour it does not have yet.
        /// </summary>
        private const float HOLLOW_EMISSION = 0.05f;

        /// <summary>
        /// The clear glass of the transparent kind (#325): the two walls of a hollow shell, exactly as
        /// <see cref="DrawShell"/> puts a bubble out, but over one colourless region and whatever the level's
        /// own balls are made of.
        /// <para>
        /// <b>It is the rock's argument (#324) with the answer turned round.</b> A kind opts out of the map's
        /// <see cref="BallStyle"/> so that "that one is different" survives all ten materials — and the whole
        /// point of THIS kind is that it has no colour to be different in, so what it opts out into is a
        /// material with no dye at all. On a bubble level it is the one undyed shell among coloured films; on a
        /// lava level it is the one thing in the frame that is not burning.
        /// </para>
        /// <para>
        /// <b>Why the shell states are repeated here rather than shared with <see cref="DrawShell"/>.</b> They
        /// are the same states and they are set twice on purpose: this draw happens on both kinds of level, and
        /// on an opaque one there is no <c>DrawShell</c> to have set them. Inheriting them would make this
        /// method correct only after a bubble draw — the exact "a uniform belongs to the renderer, not to
        /// whoever set it" trap the shot trail's two callers paid for once.
        /// </para>
        /// </summary>
        private void DrawHollow(ICamera camera)
        {
            bool any = false;
            for (int lod = 0; lod < LodCount && !any; lod++) any = _counts[HOLLOW_REGION_START + lod] > 0;

            //A field with no glass in it — every level shipped today — never touches a renderer or a device
            //state for this, and pays one compare per LOD.
            if (!any) return;

            BlendState blend = _device.BlendState;
            DepthStencilState depth = _device.DepthStencilState;
            RasterizerState raster = _device.RasterizerState;

            for (int lod = 0; lod < LodCount; lod++)
            {
                InstancedModelRenderer renderer = _renderers[lod];

                renderer.Shading = BallShading.Hollow;
                renderer.BubbleBodyOpacity = HOLLOW_BODY_OPACITY;
                renderer.EmissiveStrength = HOLLOW_EMISSION;

                //It does not breathe. The heartbeat is the cluster saying it is alive in its own colour, and
                //this ball has none — a pulsing colourless shell would be a glass ball flashing WHITE, which is
                //the loudest thing in the frame saying nothing at all.
                renderer.PulseDepth = 0f;
            }

            _device.BlendState = BlendState.AlphaBlend;

            //The far wall first, tested but not written; then the near one in the ordinary cull, writing depth.
            //Same pair, same reasons, as the bubble's two walls - and the same exception: on the Potato path a
            //transparent material has only the near one (#797), the glass one translucent shell (#863)
            if (!_renderers[0].Potato)
            {
                _device.DepthStencilState = DepthStencilState.DepthRead;
                _device.RasterizerState = RasterizerState.CullClockwise;
                SetShell(BUBBLE_FAR_WALL);
                DrawHollowPlane(camera);
            }

            _device.DepthStencilState = DepthStencilState.Default;
            _device.RasterizerState = RasterizerState.CullCounterClockwise;
            SetShell(BUBBLE_NEAR_WALL);
            DrawHollowPlane(camera);

            _device.BlendState = blend;
            _device.DepthStencilState = depth;
            _device.RasterizerState = raster;

            ApplyStyle();
        }

        //One wall of the glass, over the one region it has. No tint: the technique reads none, for the reason
        //the stone's draw states — handing a colour to a thing whose whole meaning is that it has none is what
        //this kind exists not to do. The ambient still comes from the effect params, or the unlit side of every
        //shell would fall back on DefaultLighting's dim blue (the rock's own first bug).
        //
        //DrawnCount is deliberately NOT advanced: the counts are a census of BALLS, and a crossing ball is
        //already counted in its colour's bucket. Adding the glass ghost would report more balls drawn than the
        //caller collected — the same reason DrawShell zeroes between its walls.
        private void DrawHollowPlane(ICamera camera)
        {
            for (int lod = 0; lod < LodCount; lod++)
            {
                int bucketIndex = HOLLOW_REGION_START + lod;
                int count = _counts[bucketIndex];
                if (count == 0) continue;

                _renderers[lod].Draw(camera, _buckets[bucketIndex], count, BasicEffectParamsProvider.Stone, null);
            }
        }

        /// <summary>Clear glass — the transparent kind, and the glass half of a crossing (#325).</summary>
        internal void StoreHollow(int lod, in ModelInstance instance) => StoreAt(HOLLOW_REGION_START + lod, instance);
    }
}
