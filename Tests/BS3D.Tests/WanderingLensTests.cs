using BS3D.Screens;
using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The result page's camera under the blur (#1300): the owner asked for fluid, slow and random, "like a cameraman who is
    /// bored", in place of a glance that came round on a timetable. Each word is held as a number over many endings, the sky going
    /// dark in the middle of every one.
    /// </summary>
    public class WanderingLensTests
    {
        private const int ENDINGS = 200;
        private const float SECONDS = 120f, SKY_DARK_AT = 47.3f, FRAME = 1f / 60f;

        //The wide orbit's own pose: the lens 36 units out and 2 under what it looks at
        private static readonly Vector3 LENS = new(36f, 3f, 0f), AIM = new(0f, 5f, 0f);

        private readonly record struct Pose(float Time, Vector3 Position, Vector3 Look, float FieldOfView, float Roll, float Pace);

        private static IEnumerable<Pose> Ending(int seed, float frame = FRAME, float lensY = 3f)
        {
            WanderingLens wander = new(new Random(seed));
            for (float time = 0f; time < SECONDS; time += frame)
            {
                wander.Update(frame, time < SKY_DARK_AT);

                Vector3 position = new(LENS.X, lensY, LENS.Z), target = AIM;
                float fieldOfView = MathF.PI / 3f;
                wander.Apply(ref position, ref target, ref fieldOfView, out float roll);
                yield return new Pose(time, position, Vector3.Normalize(target - position), fieldOfView, roll, wander.Pace);
            }
        }

        private static float Pitch(Vector3 look) => MathHelper.ToDegrees(MathF.Asin(look.Y));

        private static float Between(Vector3 a, Vector3 b) =>
            MathHelper.ToDegrees(2f * MathF.Asin(MathHelper.Clamp(0.5f * Vector3.Distance(a, b), 0f, 1f)));

        /// <summary>It sets out from the orbit's own pose, at rest: nothing is blended in, so nothing may show.</summary>
        [Fact]
        public void ItSetsOutFromTheOrbitAtRest()
        {
            WanderingLens still = new(new Random(1));
            Vector3 position = LENS, target = AIM;
            float fieldOfView = 1f;
            still.Apply(ref position, ref target, ref fieldOfView, out float roll);
            Assert.True(Vector3.Distance(position, LENS) < 1e-4f && Vector3.Distance(target, AIM) < 1e-3f, $"{position} {target}");
            Assert.Equal((1f, 0f, 1f), (fieldOfView, roll, still.Pace));

            Vector3 orbit = Vector3.Normalize(AIM - LENS);
            for (int seed = 0; seed < ENDINGS; seed++)
                foreach (Pose pose in Ending(seed))
                {
                    if (pose.Time > 1f) break;
                    Assert.True(Between(pose.Look, orbit) < 0.05f, $"ending {seed}: {Between(pose.Look, orbit)} degrees off after {pose.Time} s");
                }
        }

        /// <summary>
        /// Slow, and without a jerk: how fast the view turns (the orbit beside) and how fast that changes are both bounded, the moment
        /// the last shell dies included. The glance turned at 18 degrees a second and fell 35 in one frame as the sky went dark.
        /// </summary>
        [Fact]
        public void ItIsSlowAndNeverJerks()
        {
            for (int seed = 0; seed < ENDINGS; seed++)
            {
                Pose? last = null, sampled = null;
                Vector3? sampledTurn = null;
                foreach (Pose pose in Ending(seed))
                {
                    if (last is Pose before)
                    {
                        float speed = Between(pose.Look, before.Look) / FRAME;
                        Assert.True(speed < 8f, $"ending {seed} at {pose.Time} s: the view turns by {speed} degrees a second");

                        Assert.True(MathF.Abs(pose.FieldOfView - before.FieldOfView) / FRAME < MathHelper.ToRadians(1.5f));
                        Assert.True(MathF.Abs(pose.Roll - before.Roll) / FRAME < MathHelper.ToRadians(0.8f));
                        Assert.True(Vector3.Distance(pose.Position, before.Position) / FRAME < 1.6f);
                    }
                    last = pose;

                    //How fast the turn itself changes, a quarter of a second apart: between two frames it is mostly rounding
                    if (sampled is not Pose from) sampled = pose;
                    else if (pose.Time - from.Time >= 0.25f)
                    {
                        float apart = pose.Time - from.Time;
                        Vector3 turn = (pose.Look - from.Look) / apart;
                        if (sampledTurn is Vector3 turned)
                        {
                            float change = MathHelper.ToDegrees((turn - turned).Length()) / apart;
                            Assert.True(change < 2f, $"ending {seed} at {pose.Time} s: the turn changes by {change} degrees a second every second");
                        }
                        sampledTurn = turn;
                        sampled = pose;
                    }
                }
            }
        }

        /// <summary>It never stands: the rise, the dead stop and the fall of the glance are what read as a machine.</summary>
        [Fact]
        public void ItNeverStandsStill()
        {
            const float WINDOW = 4f;
            for (int seed = 0; seed < ENDINGS; seed++)
            {
                Pose? from = null;
                foreach (Pose pose in Ending(seed))
                {
                    if (pose.Time < 15f) continue;
                    from ??= pose;
                    if (pose.Time - from.Value.Time < WINDOW) continue;

                    //Degrees of view, of lens and of bank, units of the lens's own way and the orbit's four degrees a second together
                    float moved = Between(pose.Look, from.Value.Look) + MathHelper.ToDegrees(MathF.Abs(pose.FieldOfView - from.Value.FieldOfView))
                        + MathHelper.ToDegrees(MathF.Abs(pose.Roll - from.Value.Roll)) + Vector3.Distance(pose.Position, from.Value.Position)
                        + 4f * WINDOW * pose.Pace;
                    Assert.True(moved > 0.8f, $"ending {seed}: the picture stands from {from.Value.Time} s ({moved})");
                    from = pose;
                }
            }
        }

        /// <summary>It is random: no two endings look the same way, and none comes round to where it was on a timetable.</summary>
        [Fact]
        public void NoTwoEndingsAreAlike()
        {
            List<Vector3> one = new(), other = new();
            for (int seed = 0; seed < 40; seed++)
            {
                one.Clear();
                other.Clear();
                foreach (Pose pose in Ending(seed)) one.Add(pose.Look);
                foreach (Pose pose in Ending(seed + 1000)) other.Add(pose.Look);

                float apart = 0f;
                for (int i = 0; i < one.Count; i++) apart = MathF.Max(apart, Between(one[i], other[i]));
                Assert.True(apart > 8f, $"endings {seed} and {seed + 1000} are never more than {apart} degrees apart");

                //Against itself, some seconds later: a lens on a timetable is where it was
                for (float later = 8f; later <= 40f; later += 0.5f)
                {
                    int shift = (int)(later / FRAME);
                    float off = 0f;
                    for (int i = (int)(20f / FRAME); i + shift < one.Count; i++) off = MathF.Max(off, Between(one[i], one[i + shift]));
                    Assert.True(off > 3f, $"ending {seed} repeats itself after {later} s, within {off} degrees");
                }
            }
        }

        /// <summary>It travels: in half a minute under the blur the view has been well away from where it was, whatever was rolled.</summary>
        [Fact]
        public void ItGoesSomewhere()
        {
            int far = 0;
            for (int seed = 0; seed < ENDINGS; seed++)
            {
                Vector3? from = null;
                float apart = 0f;
                foreach (Pose pose in Ending(seed))
                {
                    if (pose.Time < 12f) continue;
                    if (pose.Time > 42f) break;
                    from ??= pose.Look;
                    apart = MathF.Max(apart, Between(pose.Look, from.Value));
                }
                Assert.True(apart > 4f, $"ending {seed}: the view stays within {apart} degrees for half a minute");
                if (apart > 15f) far++;
            }
            Assert.True(far > ENDINGS * 0.6f, $"only {far} of {ENDINGS} endings look more than 15 degrees away in half a minute");
        }

        /// <summary>
        /// It looks up to the fireworks while they fly and stays about the horizon once the sky is empty, and from any height of the
        /// orbit it never adds to a look as steep as the owner approved.
        /// </summary>
        [Fact]
        public void ItLooksUpWhileShellsFlyAndNeverTooSteeply()
        {
            int raised = 0;
            for (int seed = 0; seed < ENDINGS; seed++)
            {
                float highest = -90f;
                foreach (Pose pose in Ending(seed))
                {
                    if (pose.Time < SKY_DARK_AT) highest = MathF.Max(highest, Pitch(pose.Look));

                    //Four points rolled for the lit sky are behind it by then
                    if (pose.Time > SKY_DARK_AT + 4f * 10f * 1.15f)
                        Assert.True(Pitch(pose.Look) < 17f, $"ending {seed}: up {Pitch(pose.Look)} degrees at an empty sky at {pose.Time} s");
                }
                if (highest > 12f) raised++;

                foreach (float lensY in new[] { -20f, -8f, 3f, 12f })
                    foreach (Pose pose in Ending(seed, 0.25f, lensY))
                    {
                        float orbit = Pitch(Vector3.Normalize(AIM - pose.Position)), top = MathF.Max(WanderingLens.TOP_PITCH, orbit);
                        Assert.True(Pitch(pose.Look) <= top + 0.02f, $"ending {seed} from {lensY}: up {Pitch(pose.Look)} degrees, {orbit} of them the orbit's");
                    }
            }
            Assert.True(raised > ENDINGS * 0.7f, $"only {raised} of {ENDINGS} endings look up at the fireworks");
        }

        /// <summary>The same wandering at any frame rate.</summary>
        [Fact]
        public void ItDoesNotHangOnTheFrameRate()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                List<Pose> slow = new(Ending(seed, 1f / 32f)), fast = new(Ending(seed, 1f / 128f));
                for (int i = 0; i < slow.Count; i += 32)
                {
                    //The frame that ends at the same moment
                    int j = (i + 1) * 4 - 1;
                    if (j >= fast.Count || slow[i].Time > SKY_DARK_AT - 1f) break;
                    Assert.True(Between(slow[i].Look, fast[j].Look) < 0.05f, $"ending {seed} at {slow[i].Time} s: {Between(slow[i].Look, fast[j].Look)} degrees apart");
                }
            }
        }
    }
}
