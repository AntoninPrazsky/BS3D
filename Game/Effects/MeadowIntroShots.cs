using Microsoft.Xna.Framework;
using Prazsky.Core.Camera;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;

namespace BS3D.Effects
{
    /// <summary>
    /// The meadow's own shots for a chapter intro's prologue (#559, #609, #893, #1107, #1339): the valley from a hilltop, then
    /// up into the crown of an old tree from the ground by its trunk, then along the footpath beside its fence to the old oak
    /// on its knoll, then a slow arc round the bench under that oak, and last <b>the brook home</b> (<see cref="MeadowLanding"/>): down the brook
    /// at the height of its reeds, between the willows at its mouth, across the pond it runs into and round the island onto
    /// the gameplay pose itself, so no
    /// tour leg and no cut follow. Where no flight home is clear, the brook is the old run to the pond, third, and the reel
    /// cuts to the tour's last leg after the bench. The meadow opens the whole campaign, so this is the first thing the game
    /// shows a new player after its menu.
    /// <para>
    /// <b>Every one is about a thing since #609.</b> Until then the meadow had nothing standing on it and its shots were
    /// about pieces of the land — the flowers at a hand's height and the climb of a slope; the rule the prologues are held
    /// to (#559) is "each shot about one object", and the owner praised the intros that follow concrete things. The brook
    /// and the path are analytic lines on the field (<see cref="MeadowPath"/>), the very ones <c>Meadow.fx</c> draws, so a
    /// shot can follow one without asking the planting; and the planting keeps off both, so a lens on either centreline has
    /// nothing to run into. Every lens but the two low shots' (the crown's and the bench's) is lifted off the field before the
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
    /// <b>The bench is looked at close and low, from a lens that goes a part of the way round it</b> (#893, the owner's
    /// playtest: "a detailed low-angle shot of the bench under the tree … the camera moves in a half circle very slowly and
    /// is close to the objects"). It is <see cref="IntroGround.Arc"/> of <see cref="ORBIT_TURN"/> round the bench, 0.7 rising
    /// to 1.1 over the ground (the owner's note says 0.6 to 1.5), <see cref="ORBIT_SECONDS"/> long, the lens held on the
    /// bench's middle. A half circle until #1107 and 108 degrees until #1188, where the owner twice found the close-ups too
    /// long and asked for the time to go to the flight down the brook and past the trees: the arc is shorter, the pace round
    /// it the same. The radius is the bench's own figure and nothing written here — it was resized once (#891) and will be
    /// again — searched out from the figure's sphere until the whole bench is in frame, so it follows it. ⚠ <b>The lens keeps
    /// off the old trees by their STEM, not their crown</b> (<see cref="MeadowFigures.Trees"/>): the oak's crown sphere is its
    /// mesh's bounding sphere, which reaches below the ground, so a lens anywhere under the tree is inside it and every
    /// arc round the bench would be refused. What else stands low (<see cref="MeadowFigures.Solids"/>) is kept out of by
    /// its own sphere or capsule, and a lens never crosses the brook or the pond, whose bed is under water.
    /// </para>
    /// <para>
    /// <b>A tree's crown is looked up into from the ground, and the hay bales have no shot</b> (#1339, the owner: the bales
    /// "are not interesting enough to deserve a shot of their own; it would be better to watch a tree's crown, but from a
    /// steep angle from the ground"). <see cref="Crown"/> stands where the bales' orbit stood in the reel and runs as long,
    /// so the intro is no longer for it. It is another tree than the knoll's oak, which the path and the bench show.
    /// </para>
    /// </summary>
    internal static class MeadowIntroShots
    {
        //The valley: a level dolly in from the hills towards the arena, this high over the highest ground
        //under it, on the hilliest of a few rolled bearings — a view from a hilltop down into the basin. 2.8 s since the
        //bench and the bales were added (#893), at the speed it had: the run is as much shorter as the time (35 units in
        //3.4 s before).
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

        //The bench's orbit (#893): this long, at this pace round the subject, so this far round it. The pace is the owner's "very
        //slowly", and since #945 "a little more slowly" still: 32 degrees a second (39 before #945). The length is what the
        //owner has cut twice: a half circle until #1107 ("the close-ups of the hay bales and the bench are too long; I would
        //rather spend the time on animated fly-throughs"), 108 degrees until #1188 ("shorten the shots on the hay rolls and
        //on the bench, and lengthen the fly-by round the trees and over the brook"), a glance of 2 s since, the time gone to
        //the brook home's run down the brook and between the willows (MeadowLanding). The lens stands this high over the
        //ground under it, rising a little: a low angle, looking up at the subject.
        //(internal: MeadowIntroShotsTests holds the arc, the length and the pace)
        internal const float ORBIT_SECONDS = 2f;
        internal const float ORBIT_DEGREES_PER_SECOND = 32f;
        internal const float ORBIT_TURN = MathF.PI / 180f * ORBIT_DEGREES_PER_SECOND * ORBIT_SECONDS;
        //(internal: MeadowIntroShotsTests holds the lens to this band - the shot's own, inside the owner's 0.6 to 1.5)
        internal const float ORBIT_ABOVE_FROM = 0.7f;
        internal const float ORBIT_ABOVE_TO = 1.1f;

        //The crown (#1339): the two seconds the bales' orbit had, the lens in the orbit's band over the ground, going round the
        //trunk at half the orbit's pace. Looking up, a turn of the lens round the trunk turns the whole picture about its
        //middle, and the shot is asked to be calm.
        //The lens holds a point CROWN_LOOK of the way from the tree's root to its figure's middle, and stands as far off the
        //trunk as shows that point CROWN_PITCH over the horizon from the ground under the lens: so the distance is the tree's
        //own height and the slope's, and nothing written here. Every kind forks half way up to its figure's middle
        //(MeadowIntroShotsTests reads it off the meshes), so the trunk comes up from the frame's foot, where it forks, the
        //limbs fan out through the frame's middle and the leaves fill the rest.
        //The pitch is the sun's height and 22 degrees (#1340): that stands the disc low at the frame's foot, whose edge looks
        //23.6 under the middle. At 70 degrees, which held a sun 48 up in the frame, this one was under its edge.
        //Its height is the ground's under it point by point: over 1000 layouts it jumps at 53 u/s³ and tilts the view at 3.6
        //degrees a second at the most, the drone's limits 150 and 20 (IntroShotSmoothnessTests; the low orbit round the hay
        //bales this shot stands for went farther round its subject, and needed both).
        //(internal: MeadowIntroShotsTests holds the length, the turn and the angle)
        internal const float CROWN_SECONDS = 2f;
        internal const float CROWN_DEGREES_PER_SECOND = 16f;
        internal const float CROWN_TURN = MathF.PI / 180f * CROWN_DEGREES_PER_SECOND * CROWN_SECONDS;
        internal const float CROWN_PITCH = MathF.PI / 180f * 54f;
        internal const float CROWN_LOOK = 1f;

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

        //The nearest the lens comes: the subject's sphere and this much air (the sphere is the mesh's bounding figure, loose
        //round a bench's flat shape, so it stands farther off than it reads). The radius grows from there in steps until the
        //whole subject is in frame, and no farther than this multiple of the nearest: a lens farther out is not close, and
        //round a wide group it is not slow. It was 2.2 before #945 (the owner: "a little farther from the hay bales and from
        //the bench"), the bench's nearest stand 7.5 out where it was 4.8.
        private const float ORBIT_AIR = 4.9f;
        private const float RADIUS_STEP = 0.75f;
        private const float RADIUS_LIMIT = 1.75f;

        //The frame the subject must stay in (the test of it, MeadowIntroShotsTests, holds it to 0.92 and -0.74 over the poses it
        //walks, and this is the same asked at a few stands along the path and a little inside it): the 16:9 window, the
        //narrowest the game is played in (the projection is Hor+, so a wider window only adds room at the sides); the share of
        //the frame's half height and half width a point may reach (0.78 since #945, where 0.88 let the first stand that merely
        //fitted fill the frame); and how far down a point standing in the skip hint's width
        //may go, the hint taking up to 12.2 % of the frame's height at the bottom centre
        private const float NARROWEST_ASPECT = 16f / 9f;
        private const float FRAME_LIMIT = 0.78f;
        private const float FRAME_FLOOR = -0.70f;
        private const float HINT_HALF_WIDTH = 0.35f;
        private const int FRAME_STANDS = 13;

        //A subject's footprint, as the figure gives it: the bench stands inside a circle of this share of its sphere's radius
        //(1.94 of 2.6), and as high as twice its sphere's centre is over its root. Held as a cylinder, which its flat shape
        //fits inside.
        private const float FOOTPRINT_SHARE = 0.85f;
        private const int RIM_POINTS = 8;

        //Every lens point keeps this much air off every solid (the savanna's 1.2, a little more where the lens is lower than
        //anything it passes), and is never closer than this to the water's edge, past which the reeds stand (the pond's clumps
        //reach 1.5 over its shore and the brook's reach 1.5 past its bank)
        private const float MARGIN = 1.5f;
        private const float WATER_MARGIN = 3f;

        //A sight line to the subject ends this much outside its sphere, not on it: ending on the surface, rounding decides
        //whether the last sample is inside the subject's own solid, and the shot is refused by a coin
        private const float SIGHT_SLACK = 0.5f;

        //The solids that count for an orbit are the ones within its radius and this much more, so as to hold the whole
        //of a fence span whose ends are both farther off than its middle
        private const float SOLID_PAD = 8f;

        private const int TRIES = 24;

        /// <summary>The prologue for the meadow, or null when there is no meadow config.</summary>
        /// <param name="planted">The planting's figures (<see cref="SceneRenderer.MeadowFigures"/>): the old trees, up to 36
        /// tall since #609's third round and kept out of the valley shot's flight, which rides 18 to 26 over the highest
        /// ground under it, and one of them looked up into; the bench the orbit is about; and what else stands low. Null
        /// keeps nothing out and has no bench and no tree to show.</param>
        /// <param name="endPosition">The pose the intro hands the camera back at (<see cref="IntroContext.GamePosition"/>),
        /// which the brook home lands on.</param>
        /// <param name="endTarget">What that pose looks at.</param>
        /// <param name="sunDirection">Towards the dome's sun (<see cref="IntroContext.SunDirection"/>), which the crown is looked
        /// up into against; null where there is none, and the lens stands on a rolled side of the trunk.</param>
        public static IntroShot[] Build(MeadowSceneConfig meadow, MeadowFigures planted, Vector3 endPosition, Vector3 endTarget,
            float fieldOfView, Random random, Vector3? sunDirection = null)
        {
            if (meadow == null) return null;

            var ground = new IntroGround((x, z) => TerrainMirror.MeadowGround(x, z, meadow));
            if (planted?.Trees != null)
                foreach (PlantFigure tree in planted.Trees) ground.Add(tree);

            //The hilliest bearing: the ground at the run's start, where the lens stands on the hill.
            IntroShot valley = ground.Establishing("the valley", VALLEY_FROM, VALLEY_TO, VALLEY_ABOVE_FROM, VALLEY_ABOVE_TO,
                VALLEY_SECONDS, fieldOfView * 1.1f, random, TRIES, margin: 2f,
                score: bearing => ground.Height(MathF.Cos(bearing) * VALLEY_FROM, MathF.Sin(bearing) * VALLEY_FROM));

            //The order alternates what the lens does: the valley, the slow turn under a crown, the walk along the path, the
            //orbit it arrives at — the bench stands under the tree the path leads to — and the flight home (#1107). Every cut
            //changes where the lens looks: the crown's shot is the one free to stand anywhere, and it looks up where every
            //other looks along the ground
            IntroShot crown = Crown(meadow, planted, sunDirection, fieldOfView, random);
            IntroShot path = Path(meadow, fieldOfView);
            IntroShot bench = Bench(meadow, planted, fieldOfView, random);
            IntroShot home = MeadowLanding.Build(meadow, planted, endPosition, endTarget, fieldOfView, random);
            if (home != null) return IntroGround.Cut(valley, crown, path, bench, home);

            //No flight home is clear: the reel as it was, the brook a run to the pond between the crown and the path, and the
            //tour's last leg after the bench
            return IntroGround.Cut(valley, crown, Brook(meadow, fieldOfView), path, bench);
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
        /// An arc round the bench under the old oak (#893), on the arena's side of it: the bench faces the arena and the oak
        /// stands behind it, so the lens sweeps across the seat's face with the trunk and the crown for its background, the
        /// arc the middle of the half circle from the bench's one flank to the other. Null when the planting has no bench, or
        /// when no half circle on that side clears what stands there.
        /// </summary>
        internal static IntroShot Bench(MeadowSceneConfig meadow, MeadowFigures planted, float fieldOfView, Random random)
        {
            if (planted == null || planted.Bench.Reach <= 0f) return null;

            PlantFigure bench = planted.Bench;
            Vector2 centre = new(bench.Crown.X, bench.Crown.Z);
            float nearest = bench.Reach + ORBIT_AIR;
            IntroGround low = LowGround(meadow, planted, centre, nearest * RADIUS_LIMIT);

            //The facing is the arena's direction, to within the few degrees the bench stands round the oak from it
            //(MeadowScatter.BENCH_ROUND): the half circle runs from the bench's one flank to the other through its face
            float toArena = IntroGround.Bearing(-centre);
            float first = random.Next(2) == 0 ? 1f : -1f;
            var members = new[] { bench };

            for (float radius = nearest; radius <= nearest * RADIUS_LIMIT; radius += RADIUS_STEP)
                for (int turn = 0; turn < 2; turn++)
                {
                    float sign = turn == 0 ? first : -first;
                    IntroShot shot = Orbit("the bench", low, meadow, bench.Crown, members, bench.Reach, radius,
                        toArena - sign * MathF.PI * 0.5f, sign, fieldOfView);
                    if (shot != null) return shot;
                }

            return null;
        }

        /// <summary>
        /// Up into the crown of an old tree from the ground by its trunk (#1339, the owner: "watch a tree's crown, but from a
        /// steep angle from the ground"): the tallest of the old trees with a good stand, and never the knoll's oak, which the
        /// path and the bench show. The lens stands low, in the orbit's band over the cut ground, holds a point
        /// <see cref="CROWN_LOOK"/> of the way up the tree's figure, where the limbs spread over the fork, from as far off the
        /// trunk as shows it <see cref="CROWN_PITCH"/> over the horizon, and goes <see cref="CROWN_TURN"/> round the trunk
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
            float lens = TerrainMirror.Meadow(stand.X, stand.Y, meadow) + (ORBIT_ABOVE_FROM + ORBIT_ABOVE_TO) * 0.5f;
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
            Vector3[] path = low.Arc(new Vector2(look.X, look.Z), radius, middle - half, middle + half, ORBIT_ABOVE_FROM, ORBIT_ABOVE_TO,
                IntroGround.PATH_POINTS);
            if (!Dry(meadow, path) || !low.Clear(path, MARGIN, LOWEST_LENS)) return null;

            return new IntroShot("the crown", path, CROWN_SECONDS, fieldOfView * 1.1f, lookAt: look);
        }

        /// <summary>
        /// The middle <see cref="ORBIT_TURN"/> of a half circle round <paramref name="look"/> from the bearing
        /// <paramref name="from"/> in the direction <paramref name="sign"/>, or null when the half circle is not good: the
        /// subject (<paramref name="members"/>) is in frame from every stand along it, the lens is never over the water, every
        /// point keeps <see cref="MARGIN"/> off every solid, and the subject is seen from every stand.
        /// <para>
        /// ⚠ <b>The half circle is what is asked, and its middle is flown</b> (#1107). The radius is searched out from the
        /// nearest until an arc passes, and a shorter arc passes nearer, against the owner's "a little farther from the hay
        /// bales and from the bench" (#945): asked of the half circle, the subject stands where #945 put it however little of
        /// it is flown. Round the bench the nearest stand passes either way (7.5 off in each of 400 layouts); round the hay
        /// bales, which this arc was flown round too until #1339, the flown arc alone brought the lens from 11.5 to 10.1.
        /// </para>
        /// </summary>
        private static IntroShot Orbit(string name, IntroGround low, MeadowSceneConfig meadow, Vector3 look,
            PlantFigure[] members, float reach, float radius, float from, float sign, float fieldOfView)
        {
            Vector2 centre = new(look.X, look.Z);
            Vector3[] half = low.Arc(centre, radius, from, from + sign * MathF.PI, ORBIT_ABOVE_FROM, ORBIT_ABOVE_TO, IntroGround.PATH_POINTS);

            float lens = fieldOfView * 1.1f;
            if (!Dry(meadow, half)) return null;
            if (!Framed(half, look, members, lens)) return null;
            if (!low.Clear(half, MARGIN, LOWEST_LENS)) return null;
            if (!low.SightClear(half, look, reach + SIGHT_SLACK)) return null;

            //Its middle, the lens at the heights the half circle has there
            float skip = (MathF.PI - ORBIT_TURN) * 0.5f / MathF.PI;
            Vector3[] path = low.Arc(centre, radius, from + sign * MathF.PI * skip, from + sign * MathF.PI * (1f - skip),
                MathHelper.Lerp(ORBIT_ABOVE_FROM, ORBIT_ABOVE_TO, skip), MathHelper.Lerp(ORBIT_ABOVE_FROM, ORBIT_ABOVE_TO, 1f - skip),
                IntroGround.PATH_POINTS);

            return new IntroShot(name, path, ORBIT_SECONDS, lens, lookAt: look);
        }

        /// <summary>
        /// Whether the whole subject stays in frame from <see cref="FRAME_STANDS"/> stands along the path, in the narrowest
        /// window the game is played in, and its foot over the skip hint. Close and low, a subject is cut by the frame's
        /// bottom edge long before its sides: it is 3.2 high at four units, which is the lens's whole view at an angle
        /// of forty-seven degrees. The subject is a cylinder over each figure's footprint (<see cref="FOOTPRINT_SHARE"/>),
        /// as high as twice its centre stands over its root.
        /// </summary>
        private static bool Framed(Vector3[] path, Vector3 look, PlantFigure[] members, float fieldOfView)
        {
            Matrix projection = Matrix.CreatePerspectiveFieldOfView(fieldOfView, NARROWEST_ASPECT, 0.1f, 5000f);

            for (int stand = 0; stand < FRAME_STANDS; stand++)
            {
                Vector3 lens = path[(int)MathF.Round(stand / (FRAME_STANDS - 1f) * (path.Length - 1))];
                Matrix viewProjection = Matrix.CreateLookAt(lens, look, Vector3.Up) * projection;

                foreach (PlantFigure member in members)
                {
                    float footprint = member.Reach * FOOTPRINT_SHARE, height = (member.Crown.Y - member.Root.Y) * 2f;
                    for (int k = 0; k < RIM_POINTS; k++)
                    {
                        float turn = k * MathHelper.TwoPi / RIM_POINTS;
                        Vector3 foot = new(member.Root.X + MathF.Cos(turn) * footprint, member.Root.Y, member.Root.Z + MathF.Sin(turn) * footprint);
                        if (!InFrame(viewProjection, foot) || !InFrame(viewProjection, foot + Vector3.Up * height)) return false;
                    }
                }
            }

            return true;
        }

        /// <summary>Whether a point is inside the frame's limits and, standing in the skip hint's width, over its top.</summary>
        private static bool InFrame(Matrix viewProjection, Vector3 point)
        {
            Vector4 clip = Vector4.Transform(new Vector4(point, 1f), viewProjection);
            if (clip.W <= 0f) return false;

            float x = clip.X / clip.W, y = clip.Y / clip.W;
            if (MathF.Abs(x) > FRAME_LIMIT || MathF.Abs(y) > FRAME_LIMIT) return false;

            return MathF.Abs(x) > HINT_HALF_WIDTH || y >= FRAME_FLOOR;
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
        /// arena's column, every old tree by its STEM and no more (see the class's note), and the low solids within reach of
        /// the orbit round <paramref name="centre"/>. Only the near ones, because every point of every try is held against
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
