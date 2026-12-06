using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Camera;
using Prazsky.Core.Render;

namespace Prazsky.BS3D
{
    //The rock (BallKind.Rock) in the renderer (#1313): its figures, its draw and its store. Its shader is
    //Shaders/InstancedModel/BallStone.fxh; its bucket region, the draw walk and the special kinds' shared draw are in
    //BallRenderSet.cs, and its routing in BallDrawFrame.Route.
    public sealed partial class BallRenderSet
    {
        /// <summary>
        /// Wave count of a rock's mineral grain (#324) — but the figure is a <b>fleck field</b>, a product of
        /// three waves at about this count, so what it draws is roughly three times as fine as the number
        /// suggests.
        /// <para>
        /// It was 30, on the argument that grains too small and too many to count are what says "aggregate".
        /// True of a rock held in the hand and false of one seen across the arena: the band limit that keeps a
        /// fine figure from crawling had taken the whole grain out at any distance a level is played from, and
        /// the ball drew as a plain grey sphere. What identifies a rock at play distance is its value, the
        /// absence of gores, the absence of a heartbeat and the <i>lumps</i> — the grain is for the close
        /// range, where the drop cinematic, precise aim and the map editor look at one.
        /// </para>
        /// <para>
        /// 14 until #340, and it went back up because the argument above changed on one point: what identifies
        /// a rock at play distance is now its <b>silhouette</b>, which no band limit can take away. That frees
        /// the grain to be what the owner asked for — a finer surface — without owing anything to distance,
        /// and 22 is as far as it goes before the fade starts eating it at the close range it exists for.
        /// </para>
        /// </summary>
        private const float STONE_GRAIN_FREQUENCY = 22f;

        /// <summary>
        /// How far a grain carries from the body grey. Strong — over half — because it is doing on its own the
        /// job the thirteen tints do for every other ball: this is the one ball in the game that has to be
        /// recognised without a colour.
        /// <para>Full since #623 (0.55 before): the owner's verdict on the fracture-plane rock was that the contrast
        /// should be stronger, and the references' granite is pepper and salt on grey.</para>
        /// </summary>
        private const float STONE_GRAIN_CONTRAST = 1.0f;

        /// <summary>
        /// Peak height of a rock's relief, in world units — six times the vinyl's moulding and the largest ball
        /// figure in the set. A rock is the only <i>unfinished</i> surface here; everything else was cast,
        /// blown, wound, ground or glazed, and reads as smooth on purpose.
        /// </summary>
        private const float STONE_ROUGHNESS = 0.075f;

        /// <summary>
        /// How far out of round a rock is carved (#340), as a fraction of its radius — the only ball figure in
        /// the game that moves a <b>vertex</b>. Every other style shades a perfect sphere and this one no longer
        /// does, on the owner's ruling: a rock is <i>broken</i>, and an outline that is not round is the single
        /// clearest thing that can be said about one. (#271 decided the same question the other way for the
        /// gem, and both are right: a gem is <i>cut</i>, so a polygonal outline on it is a defect in the cut.)
        /// <para>
        /// Bounded by the lattice rather than by taste: the carving is inward-only, so a rock's narrowest axis
        /// is this much under its cell and its widest still exactly fills it. Much past 0.2 and the gaps left
        /// between neighbours start reading as holes in the cluster.
        /// </para>
        /// </summary>
        private const float STONE_SHAPE_DEPTH = 0.20f;

        /// <summary>
        /// What a rock radiates in its own grey. <b>It is drawn at <c>PulseDepth</c> zero, so this is a steady
        /// floor and never a beat</b> — the rock is the one ball in the game that does not breathe, and that,
        /// not any figure drawn on a sphere, is what names it across a whole field: motion is the first thing
        /// the eye reads and this is the only ball without it.
        /// <para>
        /// <b>It was zero, on the argument that a rock is dead and radiates nothing, and that was measured
        /// wrong three times before the cause was found.</b> The player looks UP at the cluster from the
        /// island, at its unlit side — and every other ball lights that side by two routes a rock has neither
        /// of: its own emission, and <c>TranslucencyStrength</c>, the light carried THROUGH a hollow shell from
        /// the key light behind it. A rock is solid and does not glow, so it was the only genuinely dark ball
        /// in the frame and it read as the 8-ball. Raising the body tint did nothing, and neither did the
        /// strongest ambient in the palette; the two missing terms were worth about as much as everything else
        /// put together.
        /// </para>
        /// <para>
        /// So it is set <i>above</i> the marble's 0.32 rather than below it, and the figure is standing in for
        /// the translucency the material cannot have. What it must never buy back is the beat.
        /// </para>
        /// </summary>
        private const float STONE_EMISSION = 0.45f;

        /// <summary>
        /// The rocks (#324): one instanced call per LOD that has any, drawn as stone whatever the level's balls
        /// are made of.
        /// <para>
        /// <b>A rock opts out of the map's <see cref="BallStyle"/>, and that is the whole reason this is a draw
        /// of its own.</b> The shading, the emission and the pulse depth are all per-renderer uniforms, so
        /// "this one ball is stone and does not breathe" cannot travel on the instance — the same argument the
        /// still plane rests on (#252), arriving a second time. What it buys is that the odd ball out reads as
        /// odd on all ten materials: a rock among glass bubbles and a rock among molten crusts are the same
        /// rock, which is what makes it a signal the player can learn once.
        /// </para>
        /// <para>
        /// The renderers are put back to the level's style afterwards through <see cref="ApplyStyle"/> rather
        /// than by restoring the fields this touched. Same discipline, one fewer thing to forget: what a style
        /// is, is exactly what that method pushes.
        /// </para>
        /// </summary>
        private void DrawRocks(ICamera camera)
        {
            bool any = false;
            for (int lod = 0; lod < LodCount && !any; lod++) any = _counts[ROCK_REGION_START + lod] > 0;

            //A field with no rocks in it — every level shipped today — never touches a renderer for this at
            //all, so the style stays pushed exactly as it was and this costs one compare per LOD.
            if (!any) return;

            for (int lod = 0; lod < LodCount; lod++)
            {
                InstancedModelRenderer renderer = _renderers[lod];

                renderer.Shading = BallShading.Stone;
                renderer.StoneGrainFrequency = STONE_GRAIN_FREQUENCY;
                renderer.StoneGrainContrast = STONE_GRAIN_CONTRAST;
                renderer.StoneRoughness = STONE_ROUGHNESS;
                renderer.StoneShapeDepth = STONE_SHAPE_DEPTH;
                renderer.EmissiveStrength = STONE_EMISSION;
                renderer.PulseDepth = 0f;
            }

            for (int lod = 0; lod < LodCount; lod++)
            {
                int bucketIndex = ROCK_REGION_START + lod;
                int count = _counts[bucketIndex];
                if (count == 0) continue;

                DrawnCount += count;
                _lodTotals[lod] += count;

                //No TINT — the stone technique reads none, and handing it a colour is what this kind exists not
                //to do — but its own material all the same. Passing null for both was the first build's bug:
                //the effect params carry the AMBIENT, which is the whole of a ball's unlit side, and null falls
                //back on DefaultLighting's dim blue. See BasicEffectParamsProvider.Stone.
                _renderers[lod].Draw(camera, _buckets[bucketIndex], count, BasicEffectParamsProvider.Stone, null);
            }

            ApplyStyle();
        }

        //A rock, into the region that has no colour in it (#324). Its own entry point rather than a flag on
        //Store, because there is no typeIndex to pass one alongside: a caller that has decided this ball is
        //stone has thereby decided its colour is not read, and a signature that still asked for one would
        //invite somebody to believe it mattered.
        internal void StoreRock(int lod, in ModelInstance instance) => StoreAt(ROCK_REGION_START + lod, instance);
    }
}
