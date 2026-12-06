using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// <b>What grows between the forest's grown trees</b> on High and Ultra (#1221): young broadleaves
    /// (<see cref="ForestYoungTreeMesh"/>) and hazels (<see cref="MeadowShrubMesh"/> in <see cref="BUSH_FORM"/>), in small groups,
    /// thickest at the clearing's edge, where the light a wood's understorey needs comes in. Where each stands, with no device:
    /// <c>ForestDressing</c> draws them, the chapter intro keeps its lens out of them, and <c>ForestUnderstoreyTests</c> holds them.
    /// <para>
    /// <b>Each stands where there is room for it, or not at all.</b> The grown trees are planted by count and never dropped
    /// (<see cref="ScatterSpacing.TRIES"/>), so a small broadleaf scattered with them now and then stood inside a spruce's skirt.
    /// This is planted last, round everything that stands already, the lamps' poles included (<see cref="Neighbour.Gap"/>): nothing is inside
    /// a crown, a hazel may stand under one that is carried over its head, and a plant that finds no room in
    /// <see cref="TRIES"/> tries is left out.
    /// </para>
    /// </summary>
    public sealed class ForestUnderstorey
    {
        /// <summary>A young tree's mesh: its height and its reach at scale 1, its roll, and whether it is a birch (its stem pale).</summary>
        internal readonly record struct TreeShape(float Height, float Reach, int Seed, bool Birch);

        /// <summary>A hazel's mesh: its reach and its height at scale 1, and its roll.</summary>
        internal readonly record struct BushShape(float Reach, float Height, int Seed);

        /// <summary>The young trees: a beech, a taller and narrower birch, and a low wide maple.</summary>
        internal static readonly TreeShape[] TREES = { new(11f, 3.1f, 1221, false), new(13.5f, 2.7f, 1222, true), new(8.5f, 2.9f, 1223, false) };

        /// <summary>The hazels.</summary>
        internal static readonly BushShape[] BUSHES = { new(2.3f, 3.5f, 1231), new(1.9f, 2.7f, 1232), new(2.7f, 3.1f, 1233) };

        /// <summary>A hazel: a vase of stems out of one foot and leaf from near the ground to its top, more open than a meadow's shrub.</summary>
        internal static readonly MeadowShrubMesh.ShrubForm BUSH_FORM = new(DomeCentre: 0.57f, DomeHalf: 0.47f, DomeLowest: -0.85f, RootSpread: 0.1f,
            Clumps: 12, ClumpMin: 0.28f, ClumpMax: 0.4f, TwigsMin: 2, TwigsMax: 3, FootSlope: 0.7f);

        /// <summary>A hazel's leaves: a card's side against its clump (the grown trees' leaf is about the size of the meadow's shrubs' twig of
        /// them) and how densely a clump is covered.</summary>
        internal const float BUSH_CARD = 0.75f, BUSH_COVER = 1.7f;

        //How many places a plant tries, how much of two crowns' radii has to lie between their axes (under 1: crowns in a wood touch),
        //and how far from a trunk and from a lamp's pole anything keeps its own edge
        private const int TRIES = 24;
        internal const float CROWNS_APART = 0.85f;
        internal const float FROM_TRUNK = 0.5f, FROM_LAMP = 2.5f;

        //A young tree leans a little further than a grown one, reaching for the light; a hazel stands as it grows
        private const float TREE_LEAN = 0.09f, BUSH_LEAN = 0.04f;

        /// <summary>The young trees and the hazels by mesh (<see cref="TREES"/>, <see cref="BUSHES"/>).</summary>
        public ModelInstance[][] Trees { get; }
        public ModelInstance[][] Bushes { get; }

        /// <summary>One plant as what stands in a lens's way: its foot, its height over it and how far it reaches from its axis.</summary>
        public readonly record struct Standing(Vector3 Foot, float Height, float Reach);

        /// <summary>Every plant, the trees first.</summary>
        public IEnumerable<Standing> All
        {
            get
            {
                for (int v = 0; v < Trees.Length; v++)
                    foreach (ModelInstance tree in Trees[v]) yield return new(tree.World.Translation, TREES[v].Height * Scale(tree.World), TREES[v].Reach * Scale(tree.World));
                for (int v = 0; v < Bushes.Length; v++)
                    foreach (ModelInstance bush in Bushes[v]) yield return new(bush.World.Translation, BUSHES[v].Height * Scale(bush.World), BUSHES[v].Reach * Scale(bush.World));
            }
        }

        private static float Scale(Matrix world) => new Vector3(world.M11, world.M12, world.M13).Length();

        /// <summary>
        /// Something that stands already, as the understorey keeps off it: its axis, its trunk's radius, its crown's, and how high over
        /// the ground that crown starts (0 a thing that fills its radius from the ground: a boulder, a spruce clothed low).
        /// </summary>
        internal readonly record struct Neighbour(Vector2 At, float Trunk, float Crown, float CrownFrom)
        {
            /// <summary>How much room a plant of <paramref name="reach"/> and <paramref name="height"/> standing at <paramref name="at"/> has from it: under 0 it stands in it.</summary>
            public float Gap(Vector2 at, float reach, float height)
            {
                float apart = Vector2.Distance(at, At);
                //Under a crown carried over its head a plant has only the trunk to keep off
                return height < CrownFrom ? apart - Trunk - reach - FROM_TRUNK : apart - MathF.Max((Crown + reach) * CROWNS_APART, Trunk + FROM_TRUNK);
            }
        }

        /// <summary>Everything that stands in the wood High and Ultra draw, as the understorey keeps off it.</summary>
        internal static List<Neighbour> Neighbours(ForestSceneConfig config, ForestScatter planting, ForestLampLayout lamps)
        {
            ForestTreeConfig trees = config.Trees;
            var standing = new List<Neighbour>();

            void Add(ModelInstance[][] buckets, Func<int, (float Trunk, float Crown, float CrownFrom)> figure)
            {
                for (int v = 0; v < buckets.Length; v++)
                {
                    (float trunk, float crown, float crownFrom) = figure(v);
                    foreach (ModelInstance item in buckets[v])
                    {
                        float s = Scale(item.World);
                        standing.Add(new Neighbour(new Vector2(item.World.M41, item.World.M43), trunk * s, crown * s, crownFrom * s));
                    }
                }
            }

            //A spruce's lowest boughs droop to about 0.6 of its bare stem (ForestLampLayout's figure)
            Add(planting.FineConifers, v =>
            {
                ForestScatterRenderer.SpruceVariant variant = ForestScatterRenderer.CONIFER_VARIANTS[v];
                return (trees.TrunkBaseRadius, trees.ConiferCrownRadius * variant.Width,
                    0.6f * trees.ConiferTrunkHeight * variant.Height * (variant.Stand ? trees.ConiferStandTrunk : 1f));
            });
            Add(planting.FineBroadleaves, v =>
            {
                (float trunkRadius, float trunkHeight, float crownRadius, _) = ForestScatterRenderer.BroadleafFigures(trees, ForestScatterRenderer.BROADLEAF_SHAPES[v]);
                return (trunkRadius, crownRadius, 0.8f * trunkHeight);
            });
            Add(planting.FineSnags, _ => (config.Snags.Radius, config.Snags.Radius * 3f, 0f));
            Add(planting.FineRocks, _ => (0f, config.Rocks.Radius * 1.3f, 0f));
            Add(planting.FineStumps, _ => (0f, config.Stumps.Radius * 1.3f, 0f));
            Add(planting.FineLogs, _ => (0f, config.Logs.Length * 0.5f, 0f));

            if (lamps != null)
                foreach (ForestLampLayout.Lamp lamp in lamps.Lamps)
                    standing.Add(new Neighbour(new Vector2(lamp.Foot.X, lamp.Foot.Z), FROM_LAMP, FROM_LAMP, float.PositiveInfinity));
            return standing;
        }

        /// <summary>The understorey of a wood that stands, its lamps' poles in it. The same seed always plants the same one.</summary>
        public static ForestUnderstorey Plant(ForestSceneConfig config, ForestScatter planting, ForestLampLayout lamps, int seed) => new(config, planting, lamps, seed);

        private ForestUnderstorey(ForestSceneConfig config, ForestScatter planting, ForestLampLayout lamps, int seed)
        {
            ForestUnderstoreyConfig figures = config.Understorey;
            var rng = new Random(unchecked(seed * 1223 + 12210));
            float Roll(float from, float to) => MathHelper.Lerp(from, to, (float)rng.NextDouble());

            //The groups' middles: evenly round the clearing, thickest at its edge
            var groups = new Vector2[Math.Max(1, figures.Groups)];
            Vector2 Place()
            {
                float bearing = Roll(0f, MathHelper.TwoPi), out1 = Roll(0f, 1f);
                return new Vector2(MathF.Cos(bearing), MathF.Sin(bearing)) * MathHelper.Lerp(figures.MinRadius, figures.MaxRadius, MathF.Pow(out1, figures.EdgeBias));
            }
            for (int g = 0; g < groups.Length; g++) groups[g] = Place();

            List<Neighbour> standing = Neighbours(config, planting, lamps);

            ModelInstance[][] Scatter(int count, int variants, Func<int, (float Height, float Reach)> figure, float lean, Func<float, float, Neighbour> own)
            {
                var planted = new List<ModelInstance>[variants];
                for (int v = 0; v < variants; v++) planted[v] = new List<ModelInstance>();
                for (int i = 0; i < count; i++)
                {
                    int variant = rng.Next(variants);
                    float scale = Roll(figures.MinScale, figures.MaxScale);
                    (float height, float reach) = figure(variant);
                    height *= scale;
                    reach *= scale;
                    for (int attempt = 0; attempt < TRIES; attempt++)
                    {
                        Vector2 at = Place();
                        if (rng.NextDouble() < figures.Grouped)
                        {
                            float off = Roll(0f, MathHelper.TwoPi), far = Roll(0f, 1f);
                            at = groups[rng.Next(groups.Length)] + new Vector2(MathF.Cos(off), MathF.Sin(off)) * (figures.GroupSpread * MathF.Sqrt(far));
                        }
                        if (at.Length() < figures.MinRadius) continue;

                        bool clear = true;
                        foreach (Neighbour neighbour in standing)
                            if (neighbour.Gap(at, reach, height) < 0f) { clear = false; break; }
                        if (!clear) continue;

                        standing.Add(own(reach, height) with { At = at });
                        planted[variant].Add(new ModelInstance(ForestScatter.PlantedWorld(at.X, TerrainMirror.Forest(at.X, at.Y, config), at.Y, scale,
                            Roll(0f, MathHelper.TwoPi), Roll(0f, lean), Roll(0f, MathHelper.TwoPi)), new Vector4(0f, 0f, 0f, 1f)));
                        break;
                    }
                }
                return Array.ConvertAll(planted, list => list.ToArray());
            }

            //The trees before the hazels, which fill in round their stems: a young tree's leaf starts about a quarter of the way up
            Trees = Scatter(figures.TreeCount, TREES.Length, v => (TREES[v].Height, TREES[v].Reach), TREE_LEAN,
                (reach, height) => new Neighbour(default, 0.2f, reach, 0.24f * height));
            Bushes = Scatter(figures.BushCount, BUSHES.Length, v => (BUSHES[v].Height, BUSHES[v].Reach), BUSH_LEAN,
                (reach, height) => new Neighbour(default, reach, reach, 0f));
        }
    }
}
