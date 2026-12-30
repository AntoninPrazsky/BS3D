using BS3D.Audio;
using Microsoft.Xna.Framework;
using Prazsky.BS3D;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace BS3D.Tests
{
    /// <summary>
    /// #1419: what is heard when balls go into water (<see cref="SplashRule"/>), over falls logged from the Game (<c>WaterFalls/*.txt</c>,
    /// each with the launch that made it): a stray ball is one plop, a cut into the cavern's lake is one splash of many dying into
    /// single plops, and no more. Whether it sounds like water is an ear's to say.
    /// </summary>
    public class SplashRuleTests
    {
        private const int SAMPLE_RATE = 44100;

        //The clock's own grain: the log has hundredths of a second
        private const float GRAIN = 0.011f;

        private static readonly string[] Falls = { "cut-88", "cut-177", "cut-297", "play", "pond-ball", "lake-misses" };

        public static IEnumerable<object[]> EveryFall() => Falls.Select(fall => new object[] { fall });

        private readonly ITestOutputHelper _output;

        public SplashRuleTests(ITestOutputHelper output) => _output = output;

        private readonly record struct Ball(float Time, float Speed, Vector3 At);

        private readonly record struct Heard(float Time, SplashStart Start);

        private static List<Ball> Fall(string name) =>
            File.ReadAllLines(Repository.Find("Tests", "BS3D.Tests", "WaterFalls", name + ".txt"))
                .Where(line => line.Length > 0 && line[0] != '#')
                .Select(line => line.Split(' ').Select(n => float.Parse(n, CultureInfo.InvariantCulture)).ToArray())
                .Select(n => new Ball(n[0], n[1], new Vector3(n[2], n[3], n[4]))).ToList();

        private static List<Heard> Run(IEnumerable<Ball> balls, SplashRule rule = null)
        {
            rule ??= new SplashRule();
            var heard = new List<Heard>();
            foreach (Ball ball in balls)
            {
                SplashStart start = rule.Enter(ball.Time, ball.Speed, ball.At);
                if (start.Sound != SplashSound.None) heard.Add(new Heard(ball.Time, start));
            }
            return heard;
        }

        private static int Count(IEnumerable<Heard> heard, SplashSound sound) => heard.Count(h => h.Start.Sound == sound);

        [Fact]
        public void A_stray_ball_is_one_plop_where_it_went_in()
        {
            Ball ball = Assert.Single(Fall("pond-ball"));
            Heard heard = Assert.Single(Run(new[] { ball }));
            Assert.Equal(SplashSound.One, heard.Start.Sound);
            Assert.Equal(ball.At, heard.Start.At);
            Assert.True(heard.Start.Level > 0.6f, "a stray ball is not a quiet one");

            //Two misses four seconds apart: each its own, the second as loud as the first
            List<Heard> misses = Run(Fall("lake-misses"));
            Assert.Equal(2, misses.Count);
            Assert.All(misses, miss => Assert.Equal(SplashSound.One, miss.Start.Sound));
            Assert.Equal(misses[0].Start.Level, misses[1].Start.Level);
        }

        /// <summary>The ruling this rule is for: a drained cluster was one sound again and again. One splash of many, within the fall's
        /// first two seconds; under and after it plops, at most three before it and one a 0.8 s after, and every one quieter than the last.</summary>
        [Theory]
        [InlineData("cut-88", 88)]
        [InlineData("cut-177", 177)]
        [InlineData("cut-297", 297)]
        public void A_cut_into_the_lake_is_one_event_that_dies_away(string name, int balls)
        {
            List<Ball> fall = Fall(name);
            Assert.Equal(balls, fall.Count);
            List<Heard> heard = Run(fall);
            float lasted = fall[^1].Time;
            int plops = Count(heard, SplashSound.One);
            _output.WriteLine($"{name}: {balls} balls in {lasted:F2} s, {plops} plops and {Count(heard, SplashSound.Many)} of many");

            Heard many = Assert.Single(heard, h => h.Start.Sound == SplashSound.Many);
            Assert.InRange(many.Time, 0f, 2f);
            Assert.InRange(plops, 3, 4 + (int)(lasted / 0.8f));

            //Heard from the middle of the balls that made it
            var again = new SplashRule();
            int last = fall.FindIndex(ball => again.Enter(ball.Time, ball.Speed, ball.At).Sound == SplashSound.Many);
            Vector3 middle = Vector3.Zero;
            for (int i = 0; i < SplashRule.BURST; i++) middle += fall[last - i].At / SplashRule.BURST;
            Assert.InRange(Vector3.Distance(middle, many.Start.At), 0f, 0.001f);

            List<Heard> after = heard.Where(h => h.Start.Sound == SplashSound.One && h.Time > many.Time).ToList();
            for (int i = 1; i < after.Count; i++)
                Assert.True(after[i].Start.Level <= after[i - 1].Start.Level + 0.02f, $"{name}: the plop at {after[i].Time:F2} s is louder than the one before it");
            Assert.True(after[^1].Start.Level < 0.75f * after[0].Start.Level, $"{name} does not die away");
            Assert.True(after[0].Start.Level < 0.75f * many.Start.Level, $"{name}: a plop under the splash of many is as loud as it");
        }

        /// <summary>However tight the clump, it is one body and never one stray ball: the splash of many at its fifth ball, on the plop of its
        /// first. No logged fall has five balls so close with nothing round them, so these are made up.</summary>
        [Theory]
        [InlineData(5, 0f)]
        [InlineData(5, 0.1f)]
        [InlineData(12, 0f)]
        [InlineData(12, 0.05f)]
        [InlineData(12, 0.1f)]
        [InlineData(12, 0.15f)]
        [InlineData(60, 0.15f)]
        public void A_tight_clump_is_the_splash_of_many(int balls, float seconds)
        {
            List<Heard> heard = Run(Enumerable.Range(0, balls).Select(i => new Ball(seconds * i / (balls - 1), 20f, new Vector3(i, -34f, 0f))));
            Assert.Equal(new[] { SplashSound.One, SplashSound.Many }, heard.Select(h => h.Start.Sound));
            Assert.Equal(seconds * (SplashRule.BURST - 1) / (balls - 1), heard[1].Time, 4);
            Assert.True(heard[1].Start.Level > 0.9f, "a tight clump is not a thin one");
        }

        /// <summary>The splash of many alone does not wait: it is another recording, and comes on the plop that began its body.</summary>
        [Theory]
        [MemberData(nameof(EveryFall))]
        public void No_plop_is_nearer_the_start_before_it_than_the_least_gap_and_no_take_follows_itself(string name)
        {
            List<Heard> heard = Run(Fall(name));
            for (int i = 1; i < heard.Count; i++)
                Assert.True(heard[i].Start.Sound == SplashSound.Many || heard[i].Time - heard[i - 1].Time >= SplashRule.LEAST_GAP - GRAIN,
                    $"{name}: starts at {heard[i - 1].Time:F2} and {heard[i].Time:F2} s");

            List<int> takes = heard.Where(h => h.Start.Sound == SplashSound.One).Select(h => h.Start.Take).ToList();
            for (int i = 0; i < takes.Count; i++)
            {
                Assert.InRange(takes[i], 0, SplashRule.TAKES - 1);
                Assert.Equal(Math.Min(SplashRule.TAKES, takes.Count - i), takes.Skip(i).Take(SplashRule.TAKES).Distinct().Count());
            }
            Assert.All(heard, h => Assert.InRange(h.Start.Level, 0.15f, 1f));
            Assert.All(heard, h => Assert.InRange(h.Start.Pitch, -0.25f, 0.25f));
        }

        /// <summary>Two cuts, seconds apart, are two events: the second has a splash of many of its own, and starts as the first did.</summary>
        [Fact]
        public void Two_falls_seconds_apart_are_two_events()
        {
            List<Ball> fall = Fall("cut-88");
            float again = fall[^1].Time + 3f;
            List<Heard> heard = Run(fall.Concat(fall.Select(ball => ball with { Time = ball.Time + again })));

            Assert.Equal(2, Count(heard, SplashSound.Many));
            List<Heard> second = heard.Where(h => h.Time >= again).ToList();
            Assert.Equal(again, second[0].Time);
            Assert.Equal(heard[0].Start.Level, second[0].Start.Level);
            Assert.InRange(second.First(h => h.Start.Sound == SplashSound.Many).Time - again, 0f, 2f);
        }

        /// <summary>However long a fall goes on, no ball goes in later after the last start than the longest wait, or the big splash's own swell.</summary>
        [Theory]
        [MemberData(nameof(EveryFall))]
        public void A_long_fall_is_heard_to_its_last_ball(string name)
        {
            var rule = new SplashRule();
            float last = float.NegativeInfinity, longest = 0f;
            foreach (Ball ball in Fall(name))
            {
                if (rule.Enter(ball.Time, ball.Speed, ball.At).Sound != SplashSound.None) last = ball.Time;
                longest = MathF.Max(longest, ball.Time - last);
            }
            _output.WriteLine($"{name}: at most {longest:F2} s of balls going in unheard");
            Assert.InRange(longest, 0f, MathF.Max(SplashRule.SWELL, SplashRule.LONGEST_GAP * (1f + SplashRule.GAP_ROLL)) + GRAIN);
        }

        /// <summary>Ordinary play over the lake, a group about every second and a half: the groups run into one another, so the splash of
        /// many comes only after a lull and never sooner than its rest.</summary>
        [Fact]
        public void Play_over_the_lake_does_not_repeat_the_splash_of_many()
        {
            List<Ball> fall = Fall("play");
            List<Heard> heard = Run(fall);
            float[] many = heard.Where(h => h.Start.Sound == SplashSound.Many).Select(h => h.Time).ToArray();
            _output.WriteLine($"{fall.Count} balls in {fall[^1].Time:F1} s: many at {string.Join(", ", many)}; {Count(heard, SplashSound.One)} plops");

            Assert.InRange(many.Length, 2, 4);
            for (int i = 1; i < many.Length; i++)
            {
                Assert.True(many[i] - many[i - 1] >= SplashRule.MANY_REST);
                Assert.Contains(Enumerable.Range(1, fall.Count - 1), b => fall[b].Time > many[i - 1] && fall[b].Time <= many[i]
                    && fall[b].Time - fall[b - 1].Time > SplashRule.BODY_GAP);
            }
        }

        /// <summary>
        /// Over the shipped recordings' own lengths: never more than <see cref="SplashRule.MOST_VOICES"/> sounding, and none started
        /// again while it still sounds, which is what lets each have a single voice (<c>ProceduralAudio</c>'s SPLASH_VOICES).
        /// </summary>
        [Theory]
        [MemberData(nameof(EveryFall))]
        public void The_voices_are_few_and_no_recording_is_cut_off_by_itself(string name)
        {
            float[] takes = Enumerable.Range(1, SplashRule.TAKES).Select(take => Seconds("splash-one-" + take)).ToArray();
            float many = Seconds("splash-many");
            var ends = new Dictionary<(SplashSound, int), float>();
            int most = 0;

            foreach (Heard h in Run(Fall(name)))
            {
                (SplashSound, int) voice = (h.Start.Sound, h.Start.Take);
                Assert.True(!ends.TryGetValue(voice, out float end) || end <= h.Time + GRAIN, $"{name}: {voice} is started again at {h.Time:F2} s and sounds until {end:F2}");
                ends[voice] = h.Time + (h.Start.Sound == SplashSound.Many ? many : takes[h.Start.Take]) / MathF.Pow(2f, h.Start.Pitch);
                most = Math.Max(most, ends.Values.Count(until => until > h.Time));
            }
            _output.WriteLine($"{name}: at most {most} voices");
            Assert.InRange(most, 1, SplashRule.MOST_VOICES);

            //However the balls come: the shortest a take can be away, and the big splash
            float away = 0f;
            for (int i = 1; i <= SplashRule.TAKES; i++)
                away += MathF.Max(SplashRule.LEAST_GAP, SplashRule.LEAST_GAP * MathF.Pow(SplashRule.GAP_GROWTH, i) * (1f - SplashRule.GAP_ROLL));
            Assert.True(away > takes.Max() * 1.15f, $"a take can be back after {away:F2} s and lasts {takes.Max():F2}");
            Assert.True(SplashRule.MANY_REST > many * 1.1f);
        }

        /// <summary>Why the Game hands the rule the world's clock and not the wall's: on one that runs on through a pause, a cut paused in
        /// mid-fall splashes twice. On the world's the pause is not there at all.</summary>
        [Theory]
        [InlineData(3f, 1f)]
        [InlineData(5f, 3.5f)]
        public void A_clock_that_runs_on_through_a_pause_splashes_twice(float at, float seconds)
        {
            List<Ball> fall = Fall("cut-177");
            Assert.Equal(1, Count(Run(fall), SplashSound.Many));
            Assert.Equal(2, Count(Run(fall.Select(ball => ball.Time < at ? ball : ball with { Time = ball.Time + seconds })), SplashSound.Many));
        }

        [Fact]
        public void The_same_fall_is_heard_the_same_and_a_clock_set_back_starts_afresh()
        {
            List<Ball> fall = Fall("cut-177");
            var rule = new SplashRule();
            List<Heard> first = Run(fall, rule);
            Assert.Equal(first, Run(fall));
            Assert.Equal(first, Run(fall, rule));
        }

        [Fact]
        public void A_ball_costs_no_allocation()
        {
            Ball[] fall = Fall("cut-297").ToArray();
            var rule = new SplashRule();
            rule.Enter(0f, 10f, Vector3.Zero);

            long before = GC.GetAllocatedBytesForCurrentThread();
            foreach (Ball ball in fall) rule.Enter(ball.Time, ball.Speed, ball.At);
            Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        private static float Seconds(string name) => OggTrack.Decode(Shipped.Sfx(name), SAMPLE_RATE).Length / 4 / (float)SAMPLE_RATE;
    }
}
