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
    /// level view: the lens is lower than it was, looks up, and every prism of its cluster stands in the frame at every pose.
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

        //The crystals (#1386): the lens at most this high over the lake, under the four units it flew at, and every prism of
        //the cluster inside the frame by at least this many degrees, at every pose and in every window
        private const float CRYSTAL_LENS_HEIGHT = 3f, CRYSTAL_AIR_DEGREES = 1.5f;

        //The windows the frame is checked in: the narrowest a desktop offers, the usual one and the owner's wide panel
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
            int framed = 0, reels = 0, beyond = 0;
            float leastAir = float.MaxValue, steepest = 0f, nearest = float.MaxValue, farthest = 0f;
            foreach (int seed in Seeds)
            {
                var chamber = new CavernChamber(new CavernSceneConfig(), seed);
                for (int roll = 0; roll < ROLLS; roll++)
                {
                    //The builder's own shot and the cluster it is of. The skim out over the lake, flown where no cluster could
                    //be reached clear, looks at a cluster's light from far off and frames none
                    IntroShot shot = CavernIntroShots.Crystals(chamber, MathHelper.ToRadians(45f), new Random(seed * 31 + roll), out CavernCluster cluster);
                    string where = $"seed {seed}, roll {roll}";
                    reels++;
                    if (cluster == null) continue;
                    framed++;

                    //From beyond the cluster, the island behind it, where the lens ends farther from the hall's axis than the
                    //cluster stands; and how near the glide ends
                    shot.Pose(1f, out Vector3 last, out _);
                    if (new Vector2(last.X, last.Z).Length() > new Vector2(cluster.Base.X, cluster.Base.Z).Length()) beyond++;
                    float ends = new Vector2(last.X - cluster.Base.X, last.Z - cluster.Base.Z).Length();
                    nearest = MathF.Min(nearest, ends);
                    farthest = MathF.Max(farthest, ends);

                    for (int k = 0; k <= POSES; k++)
                    {
                        float t = k / (float)POSES;
                        shot.Pose(t, out Vector3 lens, out Vector3 look);
                        Vector3 forward = Vector3.Normalize(look - lens);
                        Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.Up));
                        Vector3 up = Vector3.Cross(right, forward);
                        float halfHeight = shot.FieldOfViewAt(t) * 0.5f;
                        steepest = MathF.Max(steepest, MathHelper.ToDegrees(MathF.Asin(forward.Y)));

                        foreach (CavernPrism prism in cluster.Prisms)
                        {
                            Vector3 shoulder = prism.Base + prism.Axis * prism.Length;
                            //Its foot and its shoulder as balls of its own girth (the column is that wide; the foot's lower half
                            //is in the rock, which only asks for a little more water under it), and its apex, a point
                            (Vector3 Point, float Girth)[] points = { (prism.Base, prism.Radius), (shoulder, prism.Radius), (shoulder + prism.Axis * prism.Tip, 0f) };
                            foreach ((Vector3 point, float girth) in points)
                            {
                                Vector3 v = point - lens;
                                float depth = Vector3.Dot(v, forward);
                                Assert.True(depth > girth, $"{where}: a prism of the cluster is behind the lens at pose {k}");
                                float wide = MathF.Asin(MathF.Min(girth / v.Length(), 1f));
                                float vertical = MathF.Atan2(Vector3.Dot(v, up), depth), sideways = MathF.Atan2(Vector3.Dot(v, right), depth);
                                foreach (float aspect in Aspects)
                                {
                                    float halfWidth = MathF.Atan(MathF.Tan(halfHeight) * aspect);
                                    float air = MathHelper.ToDegrees(MathF.Min(halfHeight - MathF.Abs(vertical), halfWidth - MathF.Abs(sideways)) - wide);
                                    Assert.True(air >= CRYSTAL_AIR_DEGREES, FormattableString.Invariant(
                                        $"{where}: at pose {k} a prism's point stands {MathHelper.ToDegrees(vertical):F1} degrees up and {MathHelper.ToDegrees(sideways):F1} across in a {aspect:F2} frame of {MathHelper.ToDegrees(halfHeight):F1} by {MathHelper.ToDegrees(halfWidth):F1}: {air:F1} degrees inside it"));
                                    leastAir = MathF.Min(leastAir, air);
                                }
                            }
                        }
                    }
                }
            }

            Assert.True(framed * 2 >= reels, $"only {framed} of {reels} rolls fly a glide onto a cluster, so the frame was hardly tested");
            _output.WriteLine(FormattableString.Invariant(
                $"{framed} of {reels} rolls glide onto a cluster, {beyond} of them from beyond it, ending {nearest:F0} to {farthest:F0} units out; every prism at least {leastAir:F1} degrees inside the frame, the view at most {steepest:F1} degrees up"));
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
