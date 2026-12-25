using Microsoft.Xna.Framework;
using Prazsky.Core.Camera;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;

namespace BS3D.Effects
{
    /// <summary>
    /// The meadow's own shots for a chapter intro's prologue (#559, #609, #893, #1107, #1339, #1406): the valley from a hilltop, then
    /// up into the crown of an old tree from the ground by its trunk, then along the footpath beside its fence to the old oak
    /// on its knoll, then a still look at the pond from its bank, and last <b>the brook home</b> (<see cref="MeadowLanding"/>): down the brook
    /// at the height of its reeds, between the willows at its mouth, across the pond it runs into and round the island onto
    /// the gameplay pose itself, so no
    /// tour leg and no cut follow. Where no flight home is clear, the brook is the old run to the pond, third, and the reel
    /// cuts to the tour's last leg after the pond. The meadow opens the whole campaign, so this is the first thing the game
    /// shows a new player after its menu.
    /// <para>
    /// <b>Every one is about a thing since #609.</b> Until then the meadow had nothing standing on it and its shots were
    /// about pieces of the land — the flowers at a hand's height and the climb of a slope; the rule the prologues are held
    /// to (#559) is "each shot about one object", and the owner praised the intros that follow concrete things. The brook
    /// and the path are analytic lines on the field (<see cref="MeadowPath"/>), the very ones <c>Meadow.fx</c> draws, so a
    /// shot can follow one without asking the planting; and the planting keeps off both, so a lens on either centreline has
    /// nothing to run into. Every lens but the two low shots' (the crown's and the pond's) is lifted off the field before the
    /// brook's groove and the pond's crater are cut into it (<see cref="TerrainMirror.MeadowGround"/>, #892), so it rides over
    /// the swale as over the uncut field, and the brook's shot looks at the pond's water down in its crater; the low shots
    /// stand on the cut ground (<see cref="TerrainMirror.Meadow"/>) and keep off the water and its banks (<c>Dry</c>). Built
    /// once when the intro begins.
    /// </para>
    /// <para>
    /// <b>The brook and the path walk TOWARDS what their line arrives at since #609's third round</b>, and keep the lens
    /// on it: the owner found them stopping short in the grass, and they arrive at a pond and at an old tree now
    /// (<see cref="MeadowPath.PondCentre"/>, <see cref="MeadowPath.PathEnd"/>). Until then both shots ran outwards, away
    /// from the arena, which was also away from anything; walked the other way the brook is followed downstream and the
    /// path is walked the way a walker walks it, to the tree.
    /// </para>
    /// <para>
    /// <b>The fourth shot is still, low and close by the pond, and which one it is goes by what the tier draws</b> (#1406, the
    /// owner: "replace the close-up of the bench with a close-up of the butterflies and bumblebees by the pond", and below
    /// High "a shot of the pond itself"). Where the meadow draws its detailed insects (High and Ultra,
    /// <see cref="SceneRenderer.MeadowDrawsInsects"/>) it is <see cref="Insects"/>: the group gathered at four flowers on the
    /// bank for these three seconds (<see cref="MeadowPosy"/>), the water behind them. Elsewhere it is <see cref="Pond"/>, across
    /// the water from the arena's bank to the willows; the Potato path flies no prologue in any scene (#789), so neither.
    /// Both hold nearly still and have no arena in the frame (the pond's looks away from it, the insects' along the bank), where
    /// the brook home that follows flies over the same water towards it.
    /// </para>
    /// <para>
    /// ⚠ <b>A low lens keeps off the old trees by their STEM, not their crown</b> (<see cref="MeadowFigures.Trees"/>): a tree's
    /// crown sphere is its mesh's bounding sphere, which reaches below the ground, so a lens anywhere under the tree is inside it.
    /// What else stands low (<see cref="MeadowFigures.Solids"/>) is kept out of by its own sphere or capsule, and a lens is never
    /// over the brook or the pond.
    /// </para>
    /// <para>
    /// <b>A tree's crown is looked up into from the ground, and the hay bales have no shot</b> (#1339, the owner: the bales
    /// "are not interesting enough to deserve a shot of their own; it would be better to watch a tree's crown, but from a
    /// steep angle from the ground"). <see cref="Crown"/> stands where the bales' orbit stood in the reel and runs as long,
    /// so the intro is no longer for it. It is another tree than the knoll's oak, which the path shows.
    /// </para>
    /// </summary>
    internal static class MeadowIntroShots
    {
        //The valley: a level dolly in from the hills towards the arena, this high over the highest ground
        //under it, on the hilliest of a few rolled bearings — a view from a hilltop down into the basin
        private const float VALLEY_FROM = 195f;
        private const float VALLEY_TO = 167f;
        private const float VALLEY_ABOVE_FROM = 26f;
        internal const float VALLEY_ABOVE_TO = 18f;
        private const float VALLEY_SECONDS = 2.8f;

        //The brook: down its centreline a little over the water, the reeds and the stones passing either side, the lens
        //on the pond ahead. A stretch of it that ends short of the pond's bank, where the brook's own banks are planted.
        private const float BROOK_FROM = 22f;              //past the brook's inner end, where the stretch finishes, clear of the pond's reeds
        private const float BROOK_RUN = 32f;
        private const float BROOK_ABOVE = MeadowLanding.BROOK_ABOVE;   //over the field, the swale's banks; at 1.1 the bank stones and the reeds filled the corners of the frame
        private const float BROOK_SECONDS = 3.2f;

        //The path: along its centreline at a walker's height, the fence beside it, the lens on the old tree it leads to,
        //stopping short of its crown
        private const float PATH_FROM = 22f;               //past the path's end, where the walk finishes
        private const float PATH_RUN = 40f;
        internal const float PATH_ABOVE = 1.7f;
        private const float PATH_TREE_LOOK_UP = 7f;         //the point on the tree the lens holds: the trunk under the crown
        private const float PATH_SECONDS = 3.2f;

        //The two shots by the pond (#1406). The pond's is as long as the bench's was, whose place it takes, and the owner took it as
        //it is. The insects' runs a second longer, his ask ("we could even make that shot a little longer"): one more flight
        //between two flowers, and the intro is as much longer where they are drawn. MeadowPosy's flights are chosen for this length.
        //The lens drifts this far aside over either, which keeps a still frame alive; the side is rolled.
        //(internal: MeadowIntroShotsTests holds the lengths and the drift)
        internal const float POND_SECONDS = 2f;
        internal const float INSECTS_SECONDS = 3f;
        internal const float POND_DRIFT = 0.4f;

        //The insects: the lens and the point it holds, off the group's middle (MeadowPosy.CENTRE) and over the ground there. The
        //flowers are the field's own and stand on world cells, so the place is stated and not searched for. From the east, with
        //the pond behind them and the sun from the lens's left, a little behind it; 2.5 to 5 units off: nearer, its fur's scalloped outline and the missing head show (#1340 drew it for the play view).
        //(internal: MeadowPosyTests holds the group in this frame)
        internal static readonly Vector3 INSECTS_LENS = new(4.25f, 1.5f, -1.5f);
        internal static readonly Vector3 INSECTS_LOOK = new(1.3f, 0.92f, -0.1f);
        internal const float INSECTS_LENS_ANGLE = 0.7f;     //of the game's field of view: a longer lens, the pond large behind

        //The pond: from its arena bank, lowest over the water and with its few reeds off to the sides (#1405), a little round
        //from the arena's bearing, so that the willows stand either side of the brook's mouth across it
        private const float POND_TURN = -16f * MathF.PI / 180f;
        private const float POND_TURN_STEP = 12f * MathF.PI / 180f;   //and by this much more either way where something stands there
        private const int POND_TURNS = 7;
        private const float POND_BACK = 3.6f;               //from the shore
        internal const float POND_ABOVE = 1.35f;            //over the bank
        private const float POND_LOOK_PAST = 4.5f;          //past the pond's middle, over the water

        //The crown (#1339): the lens over the grass at the trunk's foot, going slowly round it. Looking up, a turn of the lens round
        //the trunk turns the whole picture about its middle, and the shot is asked to be calm.
        //The lens holds a point CROWN_LOOK of the way from the tree's root to its figure's middle, and stands as far off the
        //trunk as shows that point CROWN_PITCH over the horizon from the ground under the lens: so the distance is the tree's
        //own height and the slope's, and nothing written here. Every kind forks half way up to its figure's middle
        //(MeadowIntroShotsTests reads it off the meshes), so the trunk comes up from the frame's foot, where it forks, the
        //limbs fan out through the frame's middle and the leaves fill the rest.
        //The pitch is the sun's height and 22 degrees (#1340): that stands the disc low at the frame's foot, whose edge looks
        //23.6 under the middle. At 70 degrees, which held a sun 48 up in the frame, this one was under its edge.
        //Its height is the ground's under it point by point: over 1000 layouts it jumps at 23 u/s³ and tilts the view at 3.4
        //degrees a second at the most, the drone's limits 150 and 20 (IntroShotSmoothnessTests).
        //It stands clear of the tallest stalks of the grass (#1340, the owner: "a little higher, so that no grass blades clip through
        //the picture"): one blade in sixteen on High and Ultra is a stalk, the tallest past 2.2 (Blades.fxh), and from 0.7 one
        //crossed the picture in most frames. From a tenth lower one layout of 400 still had one, from here none
        //(MeadowCrownGrassTests).
        //(internal: MeadowIntroShotsTests holds the length, the turn, the angle and the lens's band over the ground)
        internal const float CROWN_SECONDS = 2f;
        internal const float CROWN_DEGREES_PER_SECOND = 16f;
        internal const float CROWN_TURN = MathF.PI / 180f * CROWN_DEGREES_PER_SECOND * CROWN_SECONDS;
        internal const float CROWN_PITCH = MathF.PI / 180f * 54f;
        internal const float CROWN_LOOK = 1f;
        internal const float CROWN_ABOVE_FROM = 2.1f;
        internal const float CROWN_ABOVE_TO = 2.5f;

        //The lowest figure's middle over its root the shot stands under: between the willows' (6.9 to 8.4 as planted) and the
        //other old trees' (from 10.3)
        internal const float CROWN_TREE_TALL = 9.5f;

        //How much of the distance the near plane is held for the arc's middle may take: its ends stand on other ground
        private const float CROWN_HOLD_SHARE = 0.95f;

        //The stand and the ground under it are found in turns; on the steepest hillside each turn leaves about a third of the error
        private const int CROWN_RADIUS_PASSES = 8;

        //How many bearings round the trunk the lens is tried at, the far side from the sun first
        private const int CROWN_BEARINGS = 12;

        //The lens is never nearer the ground than this, whatever the ground does between the points the path is built at
        private const float LOWEST_LENS = 0.5f;

        //Every lens point keeps this much air off every solid (the savanna's 1.2, a little more where the lens is lower than
        //anything it passes), and is never closer than this to the water's edge, past which the reeds stand (the pond's clumps
        //reach 1.5 over its shore and the brook's reach 1.5 past its bank)
        private const float MARGIN = 1.5f;
        private const float WATER_MARGIN = 3f;

        //The solids that count for a low shot are the ones within its reach and this much more, so as to hold the whole
        //of a fence span whose ends are both farther off than its middle
        private const float SOLID_PAD = 8f;

        private const int TRIES = 24;

        /// <summary>The prologue for the meadow, or null when there is no meadow config.</summary>
        /// <param name="planted">The planting's figures (<see cref="SceneRenderer.MeadowFigures"/>): the old trees, up to 36
        /// tall since #609's third round and kept out of the valley shot's flight, which rides 18 to 26 over the highest
        /// ground under it, and one of them looked up into; and what else stands low. Null keeps nothing out and has no tree to
        /// show.</param>
        /// <param name="endPosition">The pose the intro hands the camera back at (<see cref="IntroContext.GamePosition"/>),
        /// which the brook home lands on.</param>
        /// <param name="endTarget">What that pose looks at.</param>
        /// <param name="sunDirection">Towards the dome's sun (<see cref="IntroContext.SunDirection"/>), which the crown is looked
        /// up into against; null where there is none, and the lens stands on a rolled side of the trunk.</param>
        /// <param name="gatherInsects">Gathers the butterflies and the bees for their shot, handed the seconds into it on every frame
        /// (<see cref="SceneRenderer.CueMeadowInsects"/>); null where the tier draws none, and the shot is of the pond.</param>
        public static IntroShot[] Build(MeadowSceneConfig meadow, MeadowFigures planted, Vector3 endPosition, Vector3 endTarget,
            float fieldOfView, Random random, Vector3? sunDirection = null, Action<float> gatherInsects = null)
        {
            if (meadow == null) return null;

            var ground = new IntroGround((x, z) => TerrainMirror.MeadowGround(x, z, meadow));
            if (planted?.Trees != null)
                foreach (PlantFigure tree in planted.Trees) ground.Add(tree);

            //The hilliest bearing: the ground at the run's start, where the lens stands on the hill.
            IntroShot valley = ground.Establishing("the valley", VALLEY_FROM, VALLEY_TO, VALLEY_ABOVE_FROM, VALLEY_ABOVE_TO,
                VALLEY_SECONDS, fieldOfView * 1.1f, random, TRIES, margin: 2f,
                score: bearing => ground.Height(MathF.Cos(bearing) * VALLEY_FROM, MathF.Sin(bearing) * VALLEY_FROM));

            //The order alternates what the lens does: the valley, the slow turn under a crown, the walk along the path, the still
            //look at the pond and the flight home (#1107). Every cut
            //changes where the lens looks: the crown's shot is the one free to stand anywhere, and it looks up where every
            //other looks along the ground
            IntroShot crown = Crown(meadow, planted, sunDirection, fieldOfView, random);
            IntroShot path = Path(meadow, fieldOfView);
            float drift = random.Next(2) == 0 ? 1f : -1f;   //rolled whichever shot it is, so the tier moves nothing rolled after
            IntroShot pond = (gatherInsects != null ? Insects(meadow, planted, drift, fieldOfView, gatherInsects) : null)
                ?? Pond(meadow, planted, drift, fieldOfView);
            IntroShot home = MeadowLanding.Build(meadow, planted, endPosition, endTarget, fieldOfView, random);
            if (home != null) return IntroGround.Cut(valley, crown, path, pond, home);

            //No flight home is clear: the reel as it was, the brook a run to the pond between the crown and the path, and the
            //tour's last leg after the pond
            return IntroGround.Cut(valley, crown, Brook(meadow, fieldOfView), path, pond);
        }

        /// <summary>Down the brook a little over the water, the reeds passing either side, to the pond it runs into: the reel's
        /// brook where no flight home is clear (<see cref="MeadowLanding"/>). Its height is laid the way a drone flies the
        /// ground (<see cref="AridIntroPaths.Hug"/>, #1187): the field it runs over eases into the pond's level ground on a
        /// smoothstep whose second derivative steps at both ends, and a lens held at <see cref="BROOK_ABOVE"/> over it point by
        /// point jumped at 290 u/s³ there (the drone limit is 150, <c>IntroShotSmoothnessTests</c>).</summary>
        private static IntroShot Brook(MeadowSceneConfig meadow, float fieldOfView)
        {
            float end = meadow.ClearingRadius * MeadowPath.BROOK_START + BROOK_FROM;
            var plan = new Vector2[IntroPaths.FINE_POINTS];
            for (int i = 0; i < plan.Length; i++)
            {
                (float x, float z) = MeadowPath.BrookPoint(end + BROOK_RUN * (1f - i / (plan.Length - 1f)), 0f, meadow);
                plan[i] = new Vector2(x, z);
            }

            Vector3[] path = AridIntroPaths.Hug(plan, (x, z) => TerrainMirror.MeadowGround(x, z, meadow), BROOK_ABOVE, 0f, BROOK_SECONDS);

            (float pondX, float pondZ) = MeadowPath.PondCentre(meadow);
            return new IntroShot("the brook", path, BROOK_SECONDS, fieldOfView * 1.1f,
                lookAt: new Vector3(pondX, MeadowCarve.PondWaterLevel(meadow), pondZ));
        }

        /// <summary>Along the footpath at a walker's height, the fence beside it, to the old tree it leads to.</summary>
        private static IntroShot Path(MeadowSceneConfig meadow, float fieldOfView)
        {
            float end = meadow.ClearingRadius * MeadowPath.START + PATH_FROM;
            var path = new Vector3[IntroPaths.FINE_POINTS];
            for (int i = 0; i < path.Length; i++)
            {
                float d = end + PATH_RUN * (1f - i / (path.Length - 1f));
                float angle = meadow.PathBearing + MeadowPath.Wander(d, meadow) / d;
                float x = MathF.Cos(angle) * d, z = MathF.Sin(angle) * d;
                path[i] = new Vector3(x, TerrainMirror.MeadowGround(x, z, meadow) + PATH_ABOVE, z);
            }

            (float treeX, float treeZ) = MeadowPath.PathEnd(meadow);
            return new IntroShot("the path", path, PATH_SECONDS, fieldOfView * 1.1f,
                lookAt: new Vector3(treeX, TerrainMirror.MeadowGround(treeX, treeZ, meadow) + PATH_TREE_LOOK_UP, treeZ));
        }

        /// <summary>
        /// The butterflies and the bumblebees at the flowers on the pond's bank, from near (#1406), the water behind them. They are
        /// gathered for the shot and fly on its own clock (<see cref="MeadowPosy"/>), so <paramref name="gather"/> is handed that
        /// clock on every frame of it. Null when something stands in the way, which the planting keeps clear.
        /// </summary>
        internal static IntroShot Insects(MeadowSceneConfig meadow, MeadowFigures planted, float drift, float fieldOfView, Action<float> gather)
        {
            Vector2 middle = MeadowPosy.CENTRE;
            Vector3 ground = new(middle.X, TerrainMirror.Meadow(middle.X, middle.Y, meadow), middle.Y);

            return Still("the insects", meadow, planted, ground + INSECTS_LENS, ground + INSECTS_LOOK, drift,
                INSECTS_SECONDS, fieldOfView * INSECTS_LENS_ANGLE, gather);
        }

        /// <summary>The pond across its water from the arena's bank (#1406): the lilies, the brook's mouth and the willows either
        /// side of it. Where something stands at the lens's place it stands a little farther round the bank; null when nowhere on
        /// it is clear.</summary>
        internal static IntroShot Pond(MeadowSceneConfig meadow, MeadowFigures planted, float drift, float fieldOfView)
        {
            (float x, float z) = MeadowPath.PondCentre(meadow);
            var middle = new Vector2(x, z);
            for (int step = 0; step < POND_TURNS; step++)
            {
                float bearing = IntroGround.Bearing(-middle) + POND_TURN + (step + 1) / 2 * (step % 2 == 1 ? 1f : -1f) * POND_TURN_STEP;
                Vector2 way = IntroGround.Heading(bearing);
                Vector2 stand = middle + way * (meadow.PondRadius * MeadowPath.PondOutline(bearing) + POND_BACK);
                Vector2 look = middle - way * POND_LOOK_PAST;

                IntroShot shot = Still("the pond", meadow, planted,
                    new Vector3(stand.X, TerrainMirror.Meadow(stand.X, stand.Y, meadow) + POND_ABOVE, stand.Y),
                    new Vector3(look.X, MeadowCarve.PondWaterLevel(meadow), look.Y), drift, POND_SECONDS, fieldOfView * 1.1f, null);
                if (shot != null) return shot;
            }

            return null;
        }

        /// <summary>A lens that drifts <see cref="POND_DRIFT"/> aside through <paramref name="lens"/>, level, towards
        /// <paramref name="drift"/> (1 or -1), holding <paramref name="look"/>; or null when it is not good: over the water, or
        /// nearer than <see cref="MARGIN"/> to a stem or a low solid. What stands between it and what it looks at is not asked: by
        /// the insects the planting keeps the ground bare, and a stone on the pond's edge is part of the pond.</summary>
        private static IntroShot Still(string name, MeadowSceneConfig meadow, MeadowFigures planted, Vector3 lens, Vector3 look,
            float drift, float seconds, float fieldOfView, Action<float> onFrame)
        {
            Vector2 way = Vector2.Normalize(new Vector2(look.X - lens.X, look.Z - lens.Z));
            Vector3 aside = new Vector3(-way.Y, 0f, way.X) * (drift * POND_DRIFT * 0.5f);
            var path = new Vector3[IntroGround.PATH_POINTS];
            for (int i = 0; i < path.Length; i++) path[i] = lens + aside * (2f * i / (path.Length - 1f) - 1f);

            if (planted != null)
            {
                IntroGround low = LowGround(meadow, planted, new Vector2(lens.X, lens.Z), Vector3.Distance(lens, look));
                if (!Dry(meadow, path) || !low.Clear(path, MARGIN, LOWEST_LENS)) return null;
            }

            return new IntroShot(name, path, seconds, fieldOfView, lookAt: look, onFrame: onFrame);
        }

        /// <summary>
        /// Up into the crown of an old tree from the ground by its trunk (#1339, the owner: "watch a tree's crown, but from a
        /// steep angle from the ground"): the tallest of the old trees with a good stand, and never the knoll's oak, which the
        /// path shows. The lens stands just clear of the grass (<see cref="CROWN_ABOVE_FROM"/> to <see cref="CROWN_ABOVE_TO"/>
        /// over the cut ground), holds a point <see cref="CROWN_LOOK"/> of the way up the tree's figure, where the limbs spread
        /// over the fork, from as far off the trunk as shows it <see cref="CROWN_PITCH"/> over the horizon, and goes <see cref="CROWN_TURN"/> round the trunk
        /// while it does. The middle of that arc is the far side of the trunk from the sun, so the lens looks through the
        /// leaves towards it; where that stand is not good (a shrub, a stone or a fence in it, the water, or ground that falls
        /// away) the next tree's is tried, and where no tree has one, the other bearings round each trunk, either way in turn.
        /// The hillside does not tilt the view: the lens stands as much nearer or farther as the ground under it is higher or
        /// lower, so the view is as steep on any slope. Under the meadow's own dome the sun's disc is in the frame, low at its foot, and comes
        /// out from behind the trunk as the lens goes round (<c>MeadowIntroShotsTests</c> holds it in the frame). A tree
        /// under <see cref="CROWN_TREE_TALL"/> is passed over: the willows are, and the brook home flies between them.
        /// Null when the planting has no tree it can stand under.
        /// </summary>
        /// <param name="sunDirection">Towards the sun; null, or a sun straight overhead, has the first bearing rolled.</param>
        internal static IntroShot Crown(MeadowSceneConfig meadow, MeadowFigures planted, Vector3? sunDirection, float fieldOfView, Random random)
        {
            if (planted?.Trees == null || planted.Trees.Count == 0) return null;

            //Both rolled before any tree is tried, so what the reel rolls after this shot does not depend on what was tried
            //here (a planting with no old tree at all rolls neither; MeadowScatter always plants the knoll's oak)
            float sign = random.Next(2) == 0 ? 1f : -1f;
            float away = (float)random.NextDouble() * MathHelper.TwoPi;
            bool sunward = sunDirection is Vector3 sun && new Vector2(sun.X, sun.Z).LengthSquared() > 1e-6f;
            if (sunward)
                away = IntroGround.Bearing(-new Vector2(sunDirection.Value.X, sunDirection.Value.Z));

            (float knollX, float knollZ) = MeadowPath.PathEnd(meadow);
            var trees = new List<PlantFigure>(planted.Trees.Count);
            foreach (PlantFigure tree in planted.Trees)
                if (Vector2.Distance(new Vector2(tree.Root.X, tree.Root.Z), new Vector2(knollX, knollZ)) > tree.Stem
                    && tree.Crown.Y - tree.Root.Y >= CROWN_TREE_TALL) trees.Add(tree);
            trees.Sort((a, b) => (b.Crown.Y - b.Root.Y).CompareTo(a.Crown.Y - a.Root.Y));

            //No farther from the look than the near plane is held for: from beyond, the plane is farther out than a lens this
            //low has air for, and a hillside that falls away that much shows the tree from the side besides
            float farthest = RecoilCamera.TARGET_HOLD_DISTANCE * CROWN_HOLD_SHARE * MathF.Cos(CROWN_PITCH);

            //Every tree's stand towards the sun first, the tallest tree's first, and only then the other bearings: which tree
            //it is shows less than whether the sun is behind its leaves
            for (int round = sunward ? 0 : 1; round < 2; round++)
                foreach (PlantFigure tree in trees)
                {
                    Vector3 look = Vector3.Lerp(tree.Root, tree.Crown, CROWN_LOOK);
                    Vector2 centre = new(look.X, look.Z);
                    IntroGround low = LowGround(meadow, planted, centre, farthest);

                    for (int step = 0; step < (round == 0 ? 1 : CROWN_BEARINGS); step++)
                    {
                        //The first bearing, then one step either side of it, then two, round to its opposite
                        float bearing = away + (step + 1) / 2 * (step % 2 == 1 ? 1f : -1f) * MathHelper.TwoPi / CROWN_BEARINGS;

                        //As far off the trunk as shows the look CROWN_PITCH up from the ground the lens really stands over there
                        float radius = 0f;
                        for (int pass = 0; pass < CROWN_RADIUS_PASSES; pass++)
                            radius = CrownRadius(meadow, look, centre + IntroGround.Heading(bearing) * radius);
                        if (radius > farthest) continue;

                        IntroShot shot = Under(low, meadow, look, radius, bearing, sign, fieldOfView);
                        if (shot != null) return shot;
                    }
                }

            return null;
        }

        /// <summary>How far off a lens over <paramref name="stand"/>'s ground sees <paramref name="look"/> <see cref="CROWN_PITCH"/> up.</summary>
        private static float CrownRadius(MeadowSceneConfig meadow, Vector3 look, Vector2 stand)
        {
            float lens = TerrainMirror.Meadow(stand.X, stand.Y, meadow) + (CROWN_ABOVE_FROM + CROWN_ABOVE_TO) * 0.5f;
            return (look.Y - lens) / MathF.Tan(CROWN_PITCH);
        }

        /// <summary>
        /// The arc of <see cref="CROWN_TURN"/> round <paramref name="look"/>'s foot whose middle is the bearing
        /// <paramref name="middle"/>, flown in the direction <paramref name="sign"/> with the lens held on
        /// <paramref name="look"/> overhead, or null when it is not good: the lens is never over the water and keeps
        /// <see cref="MARGIN"/> off every stem, the tree's own among them, and every low solid.
        /// </summary>
        private static IntroShot Under(IntroGround low, MeadowSceneConfig meadow, Vector3 look, float radius, float middle, float sign, float fieldOfView)
        {
            float half = sign * CROWN_TURN * 0.5f;
            Vector3[] path = low.Arc(new Vector2(look.X, look.Z), radius, middle - half, middle + half, CROWN_ABOVE_FROM, CROWN_ABOVE_TO,
                IntroGround.PATH_POINTS);
            if (!Dry(meadow, path) || !low.Clear(path, MARGIN, LOWEST_LENS)) return null;

            return new IntroShot("the crown", path, CROWN_SECONDS, fieldOfView * 1.1f, lookAt: look);
        }

        /// <summary>Whether no point of a path is over the pond or the brook, or near enough to stand in the reeds that grow on them.</summary>
        private static bool Dry(MeadowSceneConfig meadow, Vector3[] path)
        {
            foreach (Vector3 p in path)
                if (MeadowPath.PondShore(p.X, p.Z, meadow) < WATER_MARGIN
                    || MathF.Abs(MeadowPath.BrookLateral(p.X, p.Z, meadow)) < meadow.BrookWidth * 0.5f + WATER_MARGIN)
                    return false;

            return true;
        }

        /// <summary>
        /// The ground for the two low shots: the meadow's height and what a lens at a walker's height can run into — the
        /// arena's column, every old tree by its STEM and no more (see the class's note), and the low solids within
        /// <paramref name="radius"/> of <paramref name="centre"/>. Only the near ones, because every point of every try is held against
        /// every solid and the meadow plants several hundred.
        /// </summary>
        private static IntroGround LowGround(MeadowSceneConfig meadow, MeadowFigures planted, Vector2 centre, float radius)
        {
            var low = new IntroGround((x, z) => TerrainMirror.Meadow(x, z, meadow));

            if (planted.Trees != null)
                foreach (PlantFigure tree in planted.Trees) low.Add(tree.Root, tree.Crown, tree.Stem);

            if (planted.Solids != null)
                foreach (PlantFigure solid in planted.Solids)
                {
                    float near = MathF.Min(Vector2.Distance(centre, new Vector2(solid.Root.X, solid.Root.Z)),
                        Vector2.Distance(centre, new Vector2(solid.Crown.X, solid.Crown.Z)));
                    if (near - solid.Reach - solid.Stem < radius + SOLID_PAD) low.Add(solid);
                }

            return low;
        }
    }
}
