using BS3D.Effects;
using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace BS3D.Tests
{
    /// <summary>
    /// The cavern's prologue alternates its kinds of picture (#1160, the owner: "the first shot of the animation is the ride out
    /// of the cave's tunnel - that looks good. Then comes immediately a shot from a similar angle/position onto a crystal. That
    /// should be the third shot, so the kinds of shot alternate"). Held over the real builder and real halls: the order, and
    /// what makes it matter, that the passage and the crystals are both glides low over the lake at a cluster and the island,
    /// and the shaft played between them is an arc higher up that looks up its beam. ⚠ The cut rule the cities and the volcano
    /// hold (a turn of the view or a move of the lens) does not tell the two glides apart: cut together, they stood some 350
    /// units apart and faced nearly opposite ways, and still read as one shot. The clearances are
    /// <see cref="CavernChamberTests"/>'.
    /// <para>
    /// And the crystals are seen whole (#1386, the owner: "in the close look at the crystal the camera should be lower and
    /// look at the crystal at an angle, so that all of it is seen, its tip included"): until then the glide flew four units
    /// over the lake with its look fixed low on the cluster, level within <c>GLIDE_PITCH_DEGREES</c> as this test then asked
    /// of it, and the tip of the main prism left the frame as the lens closed in. So the crystals are no longer held to a
    /// level view: the lens is lower than it was, looks up, and every vertex of its cluster's mesh, projected as the game
    /// projects it, stands in the picture at every pose. ⚠ The mesh and the matrices, not the builder's own measure of a
    /// prism: a check that repeats the fit's formula only says the fit met its own figure.
    /// </para>
    /// </summary>
    public class CavernIntroShotsTests
    {
        private static readonly int[] Seeds = { 0, 1, 7, 42 };
        private const int ROLLS = 6;

        //A level glide low over the lake (the passage): the lens at most this high over the water and the view within this
        //many degrees of level, at every pose of the shot; and a look up, the view at least this many degrees over level at
        //every pose
        private const float GLIDE_HEIGHT = 20f, GLIDE_PITCH_DEGREES = 18f, LOOK_UP_DEGREES = 20f;

        //The crystals (#1386): the lens at most this high over the lake, under the four units it flew at, and every vertex of
        //the cluster's own mesh inside this share of the picture's half height and half width (1 is the edge), at every
        //pose and in every window
        private const float CRYSTAL_LENS_HEIGHT = 3f, IN_PICTURE = 0.95f;

        //The windows the picture is checked in: a 4:3 one, the 16:9 the game targets and the owner's wide panel
        private static readonly float[] Aspects = { 4f / 3f, 16f / 9f, 2.4f };

        private const int POSES = 60;

        private readonly ITestOutputHelper _output;

        public CavernIntroShotsTests(ITestOutputHelper output) => _output = output;

        [Fact]
        public void The_reel_is_the_passage_the_shaft_the_crystals_and_the_underside()
        {
            foreach (int seed in Seeds)
            {
                var chamber = new CavernChamber(new CavernSceneConfig(), seed);
                for (int roll = 0; roll < ROLLS; roll++)
                {
                    string[] names = CavernIntroShots.Build(chamber, MathHelper.ToRadians(45f), new Random(seed * 31 + roll)).Select(s => s.Name).ToArray();
                    Assert.Contains(names[0], new[] { "the passage", "the hall" });
                    Assert.Equal(new[] { "the shaft", "the crystals", "the underside" }, names.Skip(1).ToArray());
                }
            }
        }

        [Fact]
        public void The_two_glides_over_the_lake_stand_apart_with_a_look_up_the_shaft_between_them()
        {
            float glideHighest = 0f, glideSteepest = 0f, between = float.MaxValue;
            int passages = 0;
            foreach (int seed in Seeds)
            {
                var chamber = new CavernChamber(new CavernSceneConfig(), seed);
                for (int roll = 0; roll < ROLLS; roll++)
                {
                    IntroShot[] shots = CavernIntroShots.Build(chamber, MathHelper.ToRadians(45f), new Random(seed * 31 + roll));
                    string where = $"seed {seed}, roll {roll}";

                    //The two glides: the crystals always, the passage where the reel opens on one (the hall is high over the lake)
                    int crystals = Array.FindIndex(shots, s => s.Name == "the crystals");
                    Assert.True(crystals >= 0, $"{where}: no crystals");
                    bool opensOnThePassage = shots[0].Name == "the passage";
                    if (opensOnThePassage)
                    {
                        passages++;
                        Range(chamber, shots[0], out float lowest, out float highest, out float least, out float most);
                        Assert.True(highest <= GLIDE_HEIGHT && MathF.Max(-least, most) <= GLIDE_PITCH_DEGREES,
                            FormattableString.Invariant($"{where}: '{shots[0].Name}' flies {lowest:F1}-{highest:F1} over the lake looking {least:F1} to {most:F1} degrees up, not a level glide"));
                        glideHighest = MathF.Max(glideHighest, highest);
                        glideSteepest = MathF.Max(glideSteepest, MathF.Max(-least, most));
                    }

                    //The crystals: lower over the lake than the glide flew before #1386, and never looking down
                    Range(chamber, shots[crystals], out float crystalsLowest, out float crystalsHighest, out float crystalsLeast, out _);
                    Assert.True(crystalsHighest <= CRYSTAL_LENS_HEIGHT && crystalsLeast >= 0f,
                        FormattableString.Invariant($"{where}: 'the crystals' flies {crystalsLowest:F1}-{crystalsHighest:F1} over the lake looking as little as {crystalsLeast:F1} degrees up"));

                    //Never next to each other: at least one shot between them, and every one of those looks up
                    if (!opensOnThePassage) continue;
                    Assert.True(crystals >= 2, $"{where}: the crystals cut straight in after the passage");
                    for (int i = 1; i < crystals; i++)
                    {
                        Range(chamber, shots[i], out _, out _, out float least, out _);
                        Assert.True(least >= LOOK_UP_DEGREES, FormattableString.Invariant($"{where}: '{shots[i].Name}' between the glides looks as little as {least:F1} degrees up"));
                        between = MathF.Min(between, least);
                    }
                }
            }

            Assert.True(passages > 0, "no reel opened on the passage, so the two glides were never tested together");
            _output.WriteLine(FormattableString.Invariant(
                $"{passages} reels open on the passage; the passage at most {glideHighest:F1} over the lake and {glideSteepest:F1} degrees off level, the shot between it and the crystals at least {between:F1} degrees up"));
        }

        [Fact]
        public void The_crystals_are_seen_whole_at_every_pose_their_tips_included()
        {
            int framed = 0, rolls = 0, beyond = 0;
            float nearest = float.MaxValue, farthest = 0f, steepest = 0f;
            var most = Vector2.Zero;
            foreach (int seed in Seeds)
            {
                var chamber = new CavernChamber(new CavernSceneConfig(), seed);
                for (int roll = 0; roll < ROLLS; roll++)
                {
                    //The builder's own shot and the cluster it is of. The skim out over the lake, flown where no cluster could
                    //be reached clear, looks at a cluster's light from far off and frames none
                    IntroShot shot = CavernIntroShots.Crystals(chamber, MathHelper.ToRadians(45f), new Random(seed * 31 + roll), out CavernCluster cluster);
                    string where = $"seed {seed}, roll {roll}";
                    rolls++;
                    if (cluster == null) continue;
                    framed++;

                    //From beyond the cluster, the island behind it, where the lens ends farther from the hall's axis than the
                    //cluster stands; and how near the glide ends
                    shot.Pose(1f, out Vector3 last, out _);
                    if (new Vector2(last.X, last.Z).Length() > new Vector2(cluster.Base.X, cluster.Base.Z).Length()) beyond++;
                    float ends = new Vector2(last.X - cluster.Base.X, last.Z - cluster.Base.Z).Length();
                    nearest = MathF.Min(nearest, ends);
                    farthest = MathF.Max(farthest, ends);

                    Vector3[] mesh = Mesh(chamber, cluster);
                    for (int k = 0; k <= POSES; k++)
                    {
                        float t = k / (float)POSES;
                        shot.Pose(t, out Vector3 lens, out Vector3 look);
                        steepest = MathF.Max(steepest, MathHelper.ToDegrees(MathF.Asin(Vector3.Normalize(look - lens).Y)));
                        most = Vector2.Max(most, InPicture(mesh, lens, look, shot.FieldOfViewAt(t), $"{where}, pose {k}"));
                    }
                }
            }

            Assert.True(framed * 2 >= rolls, $"only {framed} of {rolls} rolls fly a glide onto a cluster, so the picture was hardly tested");
            _output.WriteLine(FormattableString.Invariant(
                $"{framed} of {rolls} rolls glide onto a cluster, {beyond} of them from beyond it, ending {nearest:F0} to {farthest:F0} units out; the cluster's mesh reaches {most.Y:F2} of the picture's half height and {most.X:F2} of its half width at most, the view at most {steepest:F1} degrees up"));
        }

        [Fact]
        public void A_glide_fitted_from_either_side_keeps_its_cluster_whole_and_stays_off_the_island()
        {
            //The builder flies from beyond wherever a cluster has room behind it, which over these halls is every roll: the
            //glide from the island's side is asked for here directly, and both are held over every cluster at the water
            int[] fitted = new int[2], asked = new int[2];
            float nearestTheAxis = float.MaxValue;
            var path = new Vector3[IntroPaths.FINE_POINTS];
            foreach (int seed in Seeds)
            {
                var chamber = new CavernChamber(new CavernSceneConfig(), seed);
                foreach (CavernCluster cluster in chamber.Clusters)
                {
                    if (cluster.Base.Y > chamber.WaterY + 8f) continue;
                    Vector3[] mesh = Mesh(chamber, cluster);
                    foreach (bool beyond in new[] { true, false })
                        foreach (bool turnedLeft in new[] { true, false })
                        {
                            int side = beyond ? 0 : 1;
                            float view = MathHelper.ToRadians(45f) * (beyond ? CavernIntroShots.BEYOND_VIEW : CavernIntroShots.ISLAND_SIDE_VIEW);
                            asked[side]++;
                            if (!CavernIntroShots.CrystalGlide(chamber, cluster, CavernIntroShots.CrystalApproach(cluster, beyond, turnedLeft), view, path, out Vector3 look))
                                continue;
                            fitted[side]++;

                            string where = FormattableString.Invariant($"seed {seed}, the cluster at ({cluster.Base.X:F0}, {cluster.Base.Z:F0}), {(beyond ? "from beyond" : "from the island's side")}");
                            foreach (Vector3 lens in path)
                            {
                                InPicture(mesh, lens, look, view, where);
                                float fromTheAxis = new Vector2(lens.X, lens.Z).Length();
                                Assert.True(fromTheAxis >= ArenaIsland.RADIUS, FormattableString.Invariant($"{where}: the lens {fromTheAxis:F1} from the hall's axis, inside the island's rim"));
                                Assert.True(chamber.Clearance(lens) > 1.5f, $"{where}: the lens {chamber.Clearance(lens):0.0} from the hall");
                                if (!beyond) nearestTheAxis = MathF.Min(nearestTheAxis, fromTheAxis);
                            }
                        }
                }
            }

            Assert.True(fitted[0] > 0 && fitted[1] > 0, $"{fitted[0]} glides fitted from beyond and {fitted[1]} from the island's side: one of the two was never tested");
            _output.WriteLine(FormattableString.Invariant(
                $"fitted {fitted[0]} of {asked[0]} glides from beyond and {fitted[1]} of {asked[1]} from the island's side; from the island's side the lens comes {nearestTheAxis:F0} units from the hall's axis at the nearest"));
        }

        //The vertices the game draws of one cluster (CavernGeometry's own prisms, as the backdrop's mesh holds them)
        private static Vector3[] Mesh(CavernChamber chamber, CavernCluster cluster) =>
            CavernGeometry.BuildClusterPlain(cluster, chamber.Clusters.IndexOf(cluster)).Vertices.Select(v => v.Position).ToArray();

        //Holds every vertex inside the picture a lens at a pose draws, through the view and the projection themselves, in
        //each window; the farthest any vertex stands from the picture's middle, as shares of its half width and half height
        private static Vector2 InPicture(Vector3[] mesh, Vector3 lens, Vector3 look, float fieldOfView, string where)
        {
            var most = Vector2.Zero;
            Matrix view = Matrix.CreateLookAt(lens, look, Vector3.Up);
            foreach (float aspect in Aspects)
            {
                Matrix viewProjection = view * Matrix.CreatePerspectiveFieldOfView(fieldOfView, aspect, 0.1f, 3000f);
                foreach (Vector3 vertex in mesh)
                {
                    Vector4 clip = Vector4.Transform(vertex, viewProjection);
                    Assert.True(clip.W > 0f, $"{where}: a vertex of the cluster is behind the lens");
                    var at = new Vector2(MathF.Abs(clip.X / clip.W), MathF.Abs(clip.Y / clip.W));
                    Assert.True(at.X <= IN_PICTURE && at.Y <= IN_PICTURE, FormattableString.Invariant(
                        $"{where}: a vertex of the cluster stands at {at.X:F2} of the half width and {at.Y:F2} of the half height of a {aspect:F2} picture"));
                    most = Vector2.Max(most, at);
                }
            }
            return most;
        }

        //The lowest and the highest the shot's lens stands over the lake, and the least and the most its view looks up (degrees,
        //negative down), over POSES poses
        private static void Range(CavernChamber chamber, IntroShot shot, out float lowest, out float highest, out float least, out float most)
        {
            lowest = least = float.MaxValue;
            highest = most = float.MinValue;
            for (int k = 0; k <= POSES; k++)
            {
                shot.Pose(k / (float)POSES, out Vector3 lens, out Vector3 look);
                Vector3 view = look - lens;
                float height = lens.Y - chamber.WaterY;
                float pitch = MathHelper.ToDegrees(MathF.Atan2(view.Y, new Vector2(view.X, view.Z).Length()));
                lowest = MathF.Min(lowest, height);
                highest = MathF.Max(highest, height);
                least = MathF.Min(least, pitch);
                most = MathF.Max(most, pitch);
            }
        }
    }
}
