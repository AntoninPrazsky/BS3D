using BS3D.Effects;
using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The loss's lens keeps the net in the picture (#1354, the owner: it may look at the lowest part of the cluster, "but the
    /// red line must be in the picture: that is why the player lost"). Since the rescue window (#1334) a loss can be taken
    /// with the cluster hanging deep through the net, down to the funnel's foot; the lens used to rise over the lowest ball
    /// and look at it, and stood under the net. Held without a frame: where the lens has come to rest, the net's crossing
    /// projects inside the frame at every depth to the funnel's foot and from every side, and so does the lowest ball as deep
    /// as both fit from over the island's stone; the lens stands over the net and over the stone; and on a shallow crossing
    /// the pose is the one it always was.
    /// </summary>
    public class LineLossFramingTests
    {
        //The net's plane: the death line less half a unit (GameplayScreen's Fit of the net)
        private const float NET_Y = -8f;

        //The Game's own lens (GameplayScreen.GAME_FOV)
        private static readonly float GameFov = MathF.PI / 4.2f;

        //How deep under the net the lowest ball is kept in the frame too, from every bearing and swing below: measured, both
        //fit from over the stone to about twelve under a crossing four off the middle
        private const float BOTH_FIT_DEPTH = 10f;

        private static LineLossCinematic Settled(Vector3 net, Vector3 lowest, Vector3 eye, float underside = float.PositiveInfinity)
        {
            LineLossCinematic beat = new();
            beat.Begin(net, lowest, eye, new Vector3(0f, net.Y, 0f), GameFov, underside);
            for (int i = 0; i < 400; i++) beat.Update(1f / 60f);
            return beat;
        }

        //Where a point lands in normalised device coordinates, and whether it is in front of the lens
        private static Vector3 Projected(LineLossCinematic beat, Vector3 point, float aspect)
        {
            Matrix view = Matrix.CreateLookAt(beat.Position, beat.Target, Vector3.Up);
            Matrix projection = Matrix.CreatePerspectiveFieldOfView(beat.FieldOfView, aspect, 0.1f, 2000f);
            Vector4 clip = Vector4.Transform(new Vector4(point, 1f), view * projection);
            return new Vector3(clip.X / clip.W, clip.Y / clip.W, clip.W);
        }

        private static bool InFrame(Vector3 ndc, float edge = 0.95f) => ndc.Z > 0f && MathF.Abs(ndc.X) <= edge && MathF.Abs(ndc.Y) <= edge;

        /// <summary>
        /// Every crossing down to the funnel's foot, from five bearings, with the lowest ball swung up to three units aside,
        /// in three frame shapes: the first pose that loses the net, or the lowest ball down to <see cref="BOTH_FIT_DEPTH"/>,
        /// or puts the lens under the net or out past the island's stone; null when none does. <paramref name="pose"/> is
        /// handed the net's crossing and the lowest ball.
        /// </summary>
        private static string FirstMiss(Func<Vector3, Vector3, LineLossCinematic> pose, out int poses)
        {
            poses = 0;
            for (float depth = 0f; depth <= NET_Y - ArenaIsland.FUNNEL_BOTTOM_Y; depth += 0.5f)
                foreach (float bearing in new[] { 0f, 1.3f, 2.6f, 4.1f, 5.5f })
                    foreach (float swing in new[] { 0f, 1.5f, 3f })
                    {
                        //The crossing off the middle on this bearing, the lowest ball swung aside under it
                        Vector3 net = new(4f * MathF.Cos(bearing), NET_Y, 4f * MathF.Sin(bearing));
                        Vector3 lowest = net + new Vector3(swing * MathF.Sin(bearing), -depth, -swing * MathF.Cos(bearing));
                        LineLossCinematic beat = pose(net, lowest);
                        string at = $"depth {depth}, bearing {bearing}, swing {swing}";

                        if (beat.Position.Y <= NET_Y) return $"{at}: the lens at y {beat.Position.Y:F2} is under the net";

                        float out_ = new Vector2(beat.Position.X, beat.Position.Z).Length();
                        if (out_ > LineLossCinematic.LENS_REACH + 0.01f) return $"{at}: the lens {out_:F1} from the middle, past the stone";

                        foreach (float aspect in new[] { 16f / 9f, 21f / 9f, 4f / 3f })
                        {
                            Vector3 n = Projected(beat, net, aspect), l = Projected(beat, lowest, aspect);
                            if (!InFrame(n)) return $"{at}, aspect {aspect:F2}: the net at {n}";
                            if (depth <= BOTH_FIT_DEPTH && !InFrame(l)) return $"{at}, aspect {aspect:F2}: the lowest ball at {l}";
                        }

                        poses++;
                    }

            return null;
        }

        [Fact]
        public void The_net_and_the_lowest_ball_are_both_in_the_frame_down_to_the_funnels_foot()
        {
            Vector3 eye = new(0f, 2f, 30f);
            string miss = FirstMiss((net, lowest) => Settled(net, lowest, eye), out int poses);

            Assert.True(miss == null, miss);
            Assert.True(poses > 500, $"only {poses} poses were tried");

            //Seen to fire: the pose before #1354 is this one handed the lowest ball as both ends (risen over the ball and
            //looking at it), and it loses the net
            Assert.NotNull(FirstMiss((net, lowest) => Settled(lowest, lowest, eye), out _));
        }

        [Fact]
        public void Too_deep_for_both_the_net_stays_at_the_frames_top()
        {
            //The funnel's foot under a crossing at the middle: no stand over the stone fits both
            Vector3 net = new(1f, NET_Y, 0f), lowest = new(1f, ArenaIsland.FUNNEL_BOTTOM_Y, 0f);
            LineLossCinematic beat = Settled(net, lowest, new Vector3(0f, 2f, 30f));

            Vector3 n = Projected(beat, net, 16f / 9f), l = Projected(beat, lowest, 16f / 9f);
            Assert.True(InFrame(n) && n.Y > 0.5f, $"the net at {n}, not at the frame's top");
            Assert.False(InFrame(l), $"the lowest ball at {l}: then both fit, and this pose is not the one under test");
            Assert.True(new Vector2(beat.Position.X, beat.Position.Z).Length() <= LineLossCinematic.LENS_REACH + 0.01f);
        }

        [Fact]
        public void A_shallow_crossing_keeps_the_pose_it_always_had()
        {
            //A ball at the line, the net half a unit under it: the lens 3.2 over the ball and 13 out, looking at about the ball
            Vector3 lowest = new(4f, NET_Y + 0.5f, 0f), net = new(4f, NET_Y, 0f);
            LineLossCinematic beat = Settled(net, lowest, new Vector3(0f, 2f, 30f));

            Assert.Equal(lowest.Y + 3.2f, beat.Position.Y, 3);
            Assert.Equal(13f, new Vector2(beat.Position.X - lowest.X, beat.Position.Z - lowest.Z).Length(), 0);
            Assert.True(Vector3.Distance(beat.Target, Vector3.Lerp(net, lowest, 0.5f)) < 0.3f, $"aimed at {beat.Target}");
        }

        [Fact]
        public void Under_a_low_glass_the_lens_still_stands_over_the_net()
        {
            Vector3 net = new(2f, NET_Y, 1f), lowest = new(2f, NET_Y - 9f, 1f);
            LineLossCinematic beat = Settled(net, lowest, new Vector3(0f, 2f, 30f), underside: -5.6f);

            Assert.True(beat.Position.Y > NET_Y && beat.Position.Y < -5.6f - 1f, $"the lens at {beat.Position.Y:F2}");
            Assert.True(InFrame(Projected(beat, net, 16f / 9f)) && InFrame(Projected(beat, lowest, 16f / 9f)));
        }
    }
}
