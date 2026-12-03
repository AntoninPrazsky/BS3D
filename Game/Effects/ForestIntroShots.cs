using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;

namespace BS3D.Effects
{
    /// <summary>
    /// The forest's own shots for a chapter intro's prologue (#559): the wood from over its crowns with the
    /// clearing and the arena in it; a dolly in at eye height on a grove at the clearing's edge, in the lamps' light; a crane up
    /// beside one of the lamps until the wind turbine that powers it stands beside its shade (#1286); and a crane out of the
    /// crowns to the turbine over the wood — cut together, then cut to the tour's last leg. The spline it replaces flew a circle
    /// round the clearing at stand-off height and never went in among the trees the scene is named for.
    /// <para>
    /// <b>Built off the planting on screen</b> (<see cref="ForestScatterRenderer.Scatter"/>, rolled per launch
    /// and pinned by <c>sceneseed=</c>), as the aurora's wood shot is off its own. Each tree is taken as a column
    /// of its crown's radius from the root to its top, at its own mesh variant's proportions
    /// (<see cref="ForestScatterRenderer.ConiferMeshes"/>) and the instance's scale, widened for the lobes and
    /// the lean — so a path held clear of the columns is clear of the needles. Rocks, stumps, snags and logs
    /// are columns too, and so are the lamps and the turbine. Heights come off <see cref="TerrainMirror.Forest"/>, the mirror the
    /// trees were planted on. Built once when the intro begins; nothing here runs per frame.
    /// </para>
    /// <para>
    /// <b>Held clear of High and Ultra's wood at every tier</b> (#1286): it is the one every tier draws with five hundred and sixty
    /// trees more (#962), which the paths did not know of.
    /// </para>
    /// </summary>
    internal static class ForestIntroShots
    {
        //How far a crown's lobes and whorls wander past its authored radius, and the lean ForestScatter gives
        //a trunk (TREE_LEAN), as reach at the top.
        private const float LOBES = 1.15f;
        private const float LEAN = 0.075f;

        //The snags' tallest variant (ForestScatterRenderer builds one at 1.3 of the length).
        private const float TALLEST_SNAG = 1.3f;

        //The forest: the establishing dolly in over the crowns towards the clearing.
        private const float FOREST_FROM = 205f;
        private const float FOREST_TO = 177f;
        private const float FOREST_ABOVE_FROM = 43f;
        private const float FOREST_ABOVE_TO = 37.4f;
        private const float FOREST_SECONDS = 2.4f;

        //The grove: a slow dolly in at eye height towards the thickest grove of the planting, the lens on its
        //heart, from this much air outside its outermost crown to a few units nearer — trunks and crowns
        //filling the frame. ⚠ A run THROUGH the wood (the aurora's shot, #531) was tried first and does not
        //carry here: this wood is 240 trees over a disc 340 in radius, one per 1 500 square units, and of 240
        //rolled runs the few that cleared every crown had five trees within twelve units — a slope with a
        //skyline of crowns, not a wood. The groves are where the trees are, and the shot goes to one.
        //
        //It is a grove at the clearing's edge wherever one can be photographed (#1286), seen from the arena's side: the lamps
        //light the trunks that far (ForestLampLayout.RANGE past their ring) and the fireflies stand among them. The thickest grove of
        //the whole planting was as a rule out on the dark hills, and the shot was black shapes on a grey sky.
        private const float GROVE_REACH = 22f;
        private const float GROVE_AIR = 9f;
        private const float GROVE_DOLLY = 4.7f;
        private const float GROVE_ABOVE = 2.4f;
        private const float GROVE_SECONDS = 2.0f;
        private const float GROVE_LIT = ForestLampLayout.RING_RADIUS + 0.9f * ForestLampLayout.RANGE;
        private const int GROVE_HEADINGS = 24, GROVE_FROM_THE_ARENA = 11;

        //The lamp (#1286): a crane up beside a pole, from a man's height to this far under its bulb - under the shade's rim, so the
        //bulb is seen from the first frame to the last - with the turbine behind it. The pole stands this many degrees off
        //the turbine on the side away from its arm, so the shade hangs between the two, and the lens looks between them, its look
        //held these degrees under the bulb, so it sinks to the lit ground as the lens rises. ⚠ It stands 14 to 18 units from a pole at 49, which is inside the column
        //the other shots keep off the arena (IntroGround.ARENA_KEEP_OUT, 44): low, outside the island's rim and looking away from it,
        //it needs no more than LAMP_ARENA.
        private const float LAMP_ARENA = 32f;
        private const float LAMP_DRAW_IN = 3f;
        private const float LAMP_ABOVE_FROM = 2.4f;
        private const float LAMP_BELOW_BULB = 6.5f;
        private const float LAMP_LOOK_UNDER_FROM = 17f, LAMP_LOOK_UNDER_TO = 20f;
        private const float LAMP_LOOK_SHARE = 0.45f;
        private const float LAMP_ARM_ACROSS = 0.6f;
        private const float LAMP_SECONDS = 2.8f;
        private static readonly float[] LAMP_OFF_TURBINE = { 24f, 26f, 22f, 28f, 20f, 30f, 32f, 18f, 34f, 36f, 38f, 16f };
        private static readonly float[] LAMP_DISTANCES = { 15f, 14f, 16f, 13f, 17f, 12f, 18f, 19f, 20f };

        //The turbine (#1286): a crane out of the wood beside a tall tree's crown to over its top, drawing in on the turbine, the
        //lens on it with its rotor's tip this far under the frame's top. Between these distances from the turbine, and inside the far
        //stand's ring (ForestFarStandConfig.InnerRadius), whose trees are not in the planting.
        private const float TURBINE_NEAREST = 180f, TURBINE_FURTHEST = 330f;
        private const float TURBINE_INNER = 90f, TURBINE_OUTER = 255f;
        private const float TURBINE_DRAW_IN = 9f;
        private const float TURBINE_FROM_TOP = 0.55f;
        private const float TURBINE_OVER_TOP = 7f;
        private const float TURBINE_HEADROOM = 4f;
        private const float TURBINE_SECONDS = 2.8f;
        private const int TURBINE_BARE_STANDS = 121;
        private const float TURBINE_BARE_TOP = 26f;
        private static readonly float[] TURBINE_TREE_AIR = { 4.5f, 7f, 10f };
        private static readonly float[] TURBINE_OFF_TREE = { 34f, 42f, 28f, 50f, 60f };

        //A spruce as a sight line meets it, which passes near the trees' tops: how much of the column is left over each share of its
        //height. As the whole columns a path is held off, the wood hid the turbine from the lamps at two plantings of three.
        private static readonly (float From, float To, float Width)[] SPRUCE_SIGHT = { (0f, 0.5f, 1f), (0.5f, 0.75f, 0.6f), (0.75f, 1f, 0.35f) };

        //How far short of the hub a sight line to it ends: the turbine is a column as wide as its rotor, and the line is meant to end in it
        private const float TURBINE_REACH = 70f;

        //And how far down the tower has to be seen with it, of the rotor's radius: the hub alone was seen over a crown that hid everything
        //under it
        private const float TURBINE_SEEN_DOWN = 0.7f;

        //Two units off every column: one, and the first cut's run passed a unit under a broadleaf's crown,
        //whose underside filled a third of the frame as a black mass.
        private const float MARGIN = 2f;
        private const float ABOVE_GROUND = 1.2f;
        private const int TRIES = 24;

        /// <summary>How tall a tree's mesh is and how far its crown reaches, before the instance's scale.</summary>
        internal readonly record struct TreeFigure(float Height, float Crown);

        private readonly struct Tree(Vector3 root, float top, float crown, bool broadleaf)
        {
            public readonly Vector3 Root = root;
            public readonly float Top = top;
            public readonly float Crown = crown;
            public readonly bool Broadleaf = broadleaf;
        }

        /// <summary>The prologue for the forest on screen, or null when there is no wood. <paramref name="lamps"/> are the lamps round
        /// the island (#1166), and <paramref name="fineMeshes"/> says which wood is drawn (<c>SceneRenderer.FineMeshes</c>), so that a
        /// shot's subject is a tree that is there.</summary>
        public static IntroShot[] Build(ForestScatterRenderer wood, ForestSceneConfig forest, ForestLampLayout lamps, bool fineMeshes,
            float fieldOfView, Random random)
        {
            if (wood?.Scatter == null) return null;

            static TreeFigure[] Figures(IReadOnlyList<TreeMesh> meshes)
            {
                var figures = new TreeFigure[meshes.Count];
                for (int m = 0; m < figures.Length; m++) figures[m] = new TreeFigure(meshes[m].Height, meshes[m].CrownRadius);
                return figures;
            }

            return Build(wood.Scatter, Figures(wood.ConiferMeshes), Figures(wood.BroadleafMeshes), forest, lamps, fineMeshes, fieldOfView, random);
        }

        /// <summary>The prologue over a planting: the same, with no device (a test's).</summary>
        internal static IntroShot[] Build(ForestScatter scatter, TreeFigure[] conifers, TreeFigure[] broadleaves, ForestSceneConfig forest,
            ForestLampLayout lamps, bool fineMeshes, float fieldOfView, Random random)
        {
            if (scatter == null || forest == null) return null;

            var ground = new IntroGround((x, z) => TerrainMirror.Forest(x, z, forest));
            var sight = new IntroGround((x, z) => TerrainMirror.Forest(x, z, forest));
            var trees = new List<Tree>();

            //Every tree High and Ultra draw is a column; only those on screen are a shot's subject
            void Trees(ModelInstance[][] buckets, ModelInstance[][] drawn, TreeFigure[] figures, bool broadleaf)
            {
                for (int m = 0; m < buckets.Length && m < figures.Length; m++)
                    for (int i = 0; i < buckets[m].Length; i++)
                    {
                        Matrix world = buckets[m][i].World;
                        float scale = Scale(world);
                        float top = figures[m].Height * scale;
                        float radius = figures[m].Crown * LOBES * scale + top * LEAN;
                        Vector3 root = world.Translation;
                        ground.Add(root - Vector3.Up, root + Vector3.Up * top, radius);
                        if (broadleaf) sight.Add(root, root + Vector3.Up * top, radius);
                        else
                            foreach ((float from, float to, float width) in SPRUCE_SIGHT)
                                sight.Add(root + Vector3.Up * (top * from), root + Vector3.Up * (top * to), radius * width);
                        //The fine arrays are the others with more trees after them (ForestScatter.FineConifers)
                        if (i < drawn[m].Length) trees.Add(new Tree(root, top, radius, broadleaf));
                    }
            }

            Trees(scatter.FineConifers, scatter.ConifersAt(fineMeshes), conifers, broadleaf: false);
            Trees(scatter.FineBroadleaves, scatter.BroadleavesAt(fineMeshes), broadleaves, broadleaf: true);

            //The young trees and the hazels High and Ultra grow between them (#1221), at every tier as the trees are
            if (scatter.Understorey != null)
                foreach (ForestUnderstorey.Standing plant in scatter.Understorey.All)
                {
                    float radius = plant.Reach * LOBES + plant.Height * LEAN;
                    ground.Add(plant.Foot - Vector3.Up, plant.Foot + Vector3.Up * plant.Height * LOBES, radius);
                    sight.Add(plant.Foot, plant.Foot + Vector3.Up * plant.Height * LOBES, radius);
                }

            //A snag leans far more than a living tree (SNAG_LEAN, 0.28): its column is as wide as that lean
            //carries its top.
            Columns(ground, scatter.FineSnags, forest.Snags.Length * TALLEST_SNAG, forest.Snags.Length * TALLEST_SNAG * 0.3f);
            Columns(ground, scatter.FineLogs, forest.Logs.Radius * 3f, forest.Logs.Length * 0.6f);
            Columns(ground, scatter.FineRocks, forest.Rocks.Radius * 2f, forest.Rocks.Radius * 1.3f);
            Columns(ground, scatter.FineStumps, 2f, 1.5f);

            //The lamps' poles, each as wide as its arm and its tipped shade reach (#1166), and the turbine as wide as its rotor
            if (lamps != null)
                foreach (ForestLampLayout.Lamp lamp in lamps.Lamps)
                    ground.Add(lamp.Foot, lamp.Foot + Vector3.Up * ForestLampLayout.POLE_LENGTH, ForestLampLayout.SHADE_REACH);
            Matrix turbine = ForestTurbineLayout.World(forest);
            ground.Add(turbine.Translation, Vector3.Transform(ForestTurbineLayout.HUB + Vector3.Up * ForestTurbineLayout.ROTOR_RADIUS, turbine),
                ForestTurbineLayout.ROTOR_RADIUS + MathF.Abs(ForestTurbineLayout.HUB.Z) + MARGIN);
            Vector3 hub = Vector3.Transform(ForestTurbineLayout.HUB, turbine);

            IntroShot establishing = ground.Establishing("the forest", FOREST_FROM, FOREST_TO, FOREST_ABOVE_FROM, FOREST_ABOVE_TO,
                FOREST_SECONDS, fieldOfView * 1.1f, random, TRIES, MARGIN);

            return IntroGround.Cut(establishing, Grove(ground, trees, fieldOfView, random), Lamp(ground, sight, lamps, hub, fieldOfView, random),
                Turbine(ground, sight, trees, hub, fieldOfView, random));
        }

        /// <summary>A slow dolly in at eye height towards a thick grove at the clearing's edge, the lens on its heart.</summary>
        private static IntroShot Grove(IntroGround ground, List<Tree> trees, float fieldOfView, Random random)
        {
            //The trees by how many others stand within a grove's reach of them, thickest first, those in the lamps' light before
            //the rest of the wood
            var order = new List<(int Index, int Grove, bool Lit)>(trees.Count);
            for (int i = 0; i < trees.Count; i++)
            {
                int grove = 0;
                for (int j = 0; j < trees.Count; j++)
                    if (j != i && Vector3.Distance(trees[i].Root, trees[j].Root) < GROVE_REACH) grove++;
                order.Add((i, grove, new Vector2(trees[i].Root.X, trees[i].Root.Z).Length() < GROVE_LIT));
            }
            order.Sort((a, b) => a.Lit != b.Lit ? b.Lit.CompareTo(a.Lit) : b.Grove != a.Grove ? b.Grove.CompareTo(a.Grove) : a.Index.CompareTo(b.Index));

            for (int n = 0; n < order.Count; n++)
            {
                //The grove's heart is the middle of the trees round the seed tree, and its edge the furthest
                //crown from that heart.
                Vector3 seed = trees[order[n].Index].Root;
                Vector3 heart = Vector3.Zero;
                int members = 0;
                foreach (Tree tree in trees)
                    if (Vector3.Distance(tree.Root, seed) < GROVE_REACH) { heart += tree.Root; members++; }
                heart /= members;

                float edge = 0f;
                float crowns = 0f;
                foreach (Tree tree in trees)
                    if (Vector3.Distance(tree.Root, seed) < GROVE_REACH)
                    {
                        edge = MathF.Max(edge, Vector2.Distance(new Vector2(tree.Root.X, tree.Root.Z), new Vector2(heart.X, heart.Z)) + tree.Crown);
                        crowns += tree.Top;
                    }

                Vector3 look = heart + Vector3.Up * (0.45f * crowns / members);
                Vector2 centre = new(heart.X, heart.Z);
                Vector2 toArena = -Vector2.Normalize(centre);

                //From the arena's side, 75 degrees either way, where the light falls on what the lens sees: from behind it the grove was
                //black against the sky, with the island in the picture's corner. The next grove where no stand there is clear.
                float hand = random.Next(2) == 0 ? 1f : -1f;
                IntroGround round = ground.Near(heart, look, edge + GROVE_AIR + GROVE_DOLLY + MARGIN);
                for (int attempt = 0; attempt < GROVE_FROM_THE_ARENA; attempt++)
                {
                    float bearing = (attempt + 1) / 2 * (attempt % 2 == 0 ? hand : -hand) * MathHelper.TwoPi / GROVE_HEADINGS;
                    Vector2 away = IntroPaths.Rotate(toArena, bearing);
                    Vector3[] path = ground.Hug(centre + away * (edge + GROVE_AIR + GROVE_DOLLY), centre + away * (edge + GROVE_AIR),
                        GROVE_ABOVE, GROVE_ABOVE, IntroGround.PATH_POINTS);
                    if (!round.Clear(path, MARGIN, ABOVE_GROUND)) continue;

                    return new IntroShot("the grove", path, GROVE_SECONDS, fieldOfView * 1.15f, lookAt: look);
                }
            }

            return null;
        }

        /// <summary>A crane up beside one of the lamps, the turbine coming to stand beside its shade. Where the wood hides the
        /// turbine from every stand, the lamp alone.</summary>
        private static IntroShot Lamp(IntroGround ground, IntroGround sight, ForestLampLayout lamps, Vector3 hub, float fieldOfView, Random random)
        {
            if (lamps == null) return null;

            IntroGround clearing = ground.WithArena(LAMP_ARENA);
            int first = random.Next(lamps.Lamps.Count);

            //What can stand between a stand beside each lamp and the turbine: a few dozen solids of the wood's two thousand, which the
            //hundreds of stands below are then asked of
            var past = new IntroGround[lamps.Lamps.Count];
            for (int n = 0; n < past.Length; n++)
                past[n] = sight.WithArena(LAMP_ARENA).Near(lamps.Lamps[n].Bulb, hub, LAMP_DISTANCES[^1] + LAMP_DRAW_IN + ForestLampLayout.SHADE_REACH);

            for (int withTurbine = 1; withTurbine >= 0; withTurbine--)
                foreach (float off in LAMP_OFF_TURBINE)
                    foreach (float distance in LAMP_DISTANCES)
                        for (int n = 0; n < lamps.Lamps.Count; n++)
                        {
                            int lamp = (first + n) % lamps.Lamps.Count;
                            IntroShot shot = Lamp(clearing, past[lamp], lamps.Lamps[lamp], hub, off, distance, withTurbine == 1, fieldOfView);
                            if (shot != null) return shot;
                        }

            return null;
        }

        private static IntroShot Lamp(IntroGround clearing, IntroGround past, ForestLampLayout.Lamp lamp, Vector3 hub, float off, float distance,
            bool withTurbine, float fieldOfView)
        {
            Vector2 pole = new(lamp.Foot.X, lamp.Foot.Z);
            Vector2 toHub = Vector2.Normalize(new Vector2(hub.X, hub.Z) - pole);
            Vector2 arm = Vector2.Normalize(new Vector2(lamp.Bulb.X, lamp.Bulb.Z) - pole);
            float side = MathF.Sign(Cross(toHub, arm));

            //The pole off the turbine on the side its arm does not reach to; an arm seen end on is no lamp
            Vector2 toPole = IntroPaths.Rotate(toHub, -side * MathHelper.ToRadians(off));
            if (side * Cross(toPole, arm) < LAMP_ARM_ACROSS) return null;

            Vector2 from = pole - toPole * (distance + LAMP_DRAW_IN), to = pole - toPole * distance;
            Vector3[] path = IntroPaths.Line(new Vector3(from.X, clearing.Height(from.X, from.Y) + LAMP_ABOVE_FROM, from.Y),
                new Vector3(to.X, lamp.Bulb.Y - LAMP_BELOW_BULB, to.Y), IntroGround.PATH_POINTS);

            //The turbine seen from half-way up on, and the bulb from the first frame
            if (withTurbine && !(SeesTurbine(past, path[^1], hub) && SeesTurbine(past, path[path.Length / 2], hub))) return null;
            if (!past.Sees(path[0], lamp.Bulb, 0.5f) || !past.Sees(path[^1], lamp.Bulb, 0.5f)) return null;
            if (!clearing.Clear(path, MARGIN, ABOVE_GROUND)) return null;

            Vector2 ahead = IntroPaths.Rotate(toHub, -side * MathHelper.ToRadians(off * LAMP_LOOK_SHARE));
            var look = new Vector3[path.Length];
            for (int i = 0; i < look.Length; i++)
            {
                float bulb = MathF.Atan2(lamp.Bulb.Y - path[i].Y, new Vector2(lamp.Bulb.X - path[i].X, lamp.Bulb.Z - path[i].Z).Length());
                float up = bulb - MathHelper.ToRadians(MathHelper.Lerp(LAMP_LOOK_UNDER_FROM, LAMP_LOOK_UNDER_TO, i / (float)(look.Length - 1)));
                look[i] = path[i] + new Vector3(ahead.X * MathF.Cos(up), MathF.Sin(up), ahead.Y * MathF.Cos(up)) * 60f;
            }

            return new IntroShot("the lamp", path, LAMP_SECONDS, fieldOfView * 1.1f, lookAtPath: look);
        }

        /// <summary>A crane out of the wood beside a tall tree to over its top, the lens on the wind turbine.</summary>
        private static IntroShot Turbine(IntroGround ground, IntroGround sight, List<Tree> trees, Vector3 hub, float fieldOfView, Random random)
        {
            var order = new List<Tree>(trees.Count);
            foreach (Tree tree in trees)
            {
                float away = new Vector2(tree.Root.X, tree.Root.Z).Length();
                float off = new Vector2(tree.Root.X - hub.X, tree.Root.Z - hub.Z).Length();
                if (!tree.Broadleaf && away is > TURBINE_INNER and < TURBINE_OUTER && off is > TURBINE_NEAREST and < TURBINE_FURTHEST) order.Add(tree);
            }
            order.Sort((a, b) => b.Top.CompareTo(a.Top));

            //Low and Medium's wood has a roll in sixty with no spruce that will do: there the same crane rises out of open ground
            float bearing = MathF.Atan2(hub.Z, hub.X);
            for (int i = 0; i < TURBINE_BARE_STANDS; i++)
            {
                Vector2 stand = IntroGround.Heading(bearing + 0.1f * (i % 11 - 5)) * (130f + 10f * (i / 11));
                order.Add(new Tree(new Vector3(stand.X, ground.Height(stand.X, stand.Y), stand.Y), TURBINE_BARE_TOP, 0f, broadleaf: false));
            }

            fieldOfView *= 1.1f;
            float hand = random.Next(2) == 0 ? 1f : -1f;
            foreach (float air in TURBINE_TREE_AIR)
                foreach (Tree tree in order)
                    foreach (float off in TURBINE_OFF_TREE)
                        for (int s = 0; s < 2; s++)
                        {
                            //The tree to one side of the turbine, as near as its crown lets the lens stand
                            Vector2 root = new(tree.Root.X, tree.Root.Z);
                            Vector2 toHub = Vector2.Normalize(new Vector2(hub.X, hub.Z) - root);
                            Vector2 toTree = IntroPaths.Rotate(toHub, (s == 0 ? hand : -hand) * MathHelper.ToRadians(off));
                            Vector2 to = root - toTree * (tree.Crown + air), from = to - toHub * TURBINE_DRAW_IN;
                            Vector3[] path = IntroPaths.Line(new Vector3(from.X, tree.Root.Y + tree.Top * TURBINE_FROM_TOP, from.Y),
                                new Vector3(to.X, tree.Root.Y + tree.Top + TURBINE_OVER_TOP, to.Y), IntroGround.PATH_POINTS);
                            if (!SeesTurbine(sight, path[path.Length / 3], hub) || !SeesTurbine(sight, path[^1], hub)) continue;
                            if (!ground.Clear(path, MARGIN, ABOVE_GROUND)) continue;

                            //The look that puts the rotor's tip under the frame's top at the end of the crane
                            float distance = new Vector2(hub.X - to.X, hub.Z - to.Y).Length();
                            float tip = MathF.Atan2(hub.Y + ForestTurbineLayout.ROTOR_RADIUS - path[^1].Y, distance);
                            float up = tip + MathHelper.ToRadians(TURBINE_HEADROOM) - fieldOfView * 0.5f;
                            Vector3 look = new(hub.X, path[^1].Y + MathF.Tan(up) * distance, hub.Z);

                            return new IntroShot("the turbine", path, TURBINE_SECONDS, fieldOfView, lookAt: look);
                        }

            return null;
        }

        //The hub and the tower under it, seen from a lens
        private static bool SeesTurbine(IntroGround sight, Vector3 lens, Vector3 hub) =>
            sight.Sees(lens, hub, TURBINE_REACH) && sight.Sees(lens, hub - Vector3.Up * (TURBINE_SEEN_DOWN * ForestTurbineLayout.ROTOR_RADIUS), TURBINE_REACH);

        //Positive where b points to the right of a, seen from over it (x to the right, z towards the viewer)
        private static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;

        private static void Columns(IntroGround ground, ModelInstance[][] buckets, float height, float radius)
        {
            foreach (ModelInstance[] bucket in buckets)
                foreach (ModelInstance thing in bucket)
                {
                    float scale = Scale(thing.World);
                    Vector3 root = thing.World.Translation;
                    ground.Add(root - Vector3.Up, root + Vector3.Up * (height * scale), radius * scale);
                }
        }

        private static float Scale(Matrix world) => new Vector3(world.M11, world.M12, world.M13).Length();
    }
}
