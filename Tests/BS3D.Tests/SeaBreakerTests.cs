using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The swell striking the island of the sea scene (#1267): the CPU's copy of the waves against the shader's, when and where
    /// it strikes, what a lens is shown of it, and the rock under the platform the troughs uncover.
    /// </summary>
    public class SeaBreakerTests
    {
        private static readonly SeaSceneConfig Config = new();
        private static readonly Vector2 Wind = Vector2.Normalize(Config.Wind.ToVector2());
        private const float CELL = SeaBackdrop.SEA_EXTENT / (SeaBackdrop.SEA_GRID_N - 1);

        //The island's top over the sea's mean level
        private static readonly float RIM = ArenaIsland.TOP_Y - Config.LevelY;

        private static BreakerStrikes Strikes() => new(SeaBreakers.WALL_RADIUS, Config.WaveAmplitude, Config.WaveSpeed, CELL);

        private static float Height(in BreakerStrike strike) => strike.Speed * strike.Speed / (2f * SeaSwell.GRAVITY);

        /// <summary>Every strike of <paramref name="seconds"/> from the clock's tenth second on.</summary>
        private static List<BreakerStrike> Over(float seconds)
        {
            BreakerStrikes strikes = Strikes();
            List<BreakerStrike> all = new();
            strikes.Advance(10f);
            for (float from = 10f; from < 10f + seconds; from += 1f)
            {
                strikes.Advance(from + 1f);
                for (int i = strikes.Count - 1; i >= 0; i--)
                    if (strikes[i].Time > from - 0.5f / BreakerStrikes.TICKS && strikes[i].Time < from + 1f - 1.5f / BreakerStrikes.TICKS) all.Add(strikes[i]);
            }
            return all;
        }

        /// <summary>How high the swell stands at the wall, before the run-up: the sum <c>Sea.fx</c>'s vertex program heaves by.</summary>
        private static float Swell(float bearing, float time)
        {
            Vector2 at = BreakerStrikes.Outward(bearing) * SeaBreakers.WALL_RADIUS;
            float height = 0f;
            for (int i = 0; i < SeaSwell.WAVES; i++)
                height += Config.WaveAmplitude * SeaSwell.Amplitudes[i] * SeaSwell.Carried(i, CELL)
                    * MathF.Sin(SeaSwell.Wavenumber(i) * Vector2.Dot(SeaSwell.Heading(i), at) - SeaSwell.Frequency(i, Config.WaveSpeed) * time + SeaSwell.Phases[i]);
            return height;
        }

        private static float Constant(string shader, string name)
        {
            Match match = Regex.Match(shader, $@"static const float {name} = (-?[0-9.]+);");
            Assert.True(match.Success, $"no constant {name}");
            return float.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        private static float[] Numbers(string shader, string table)
        {
            Match match = Regex.Match(shader, $@"static const float2? {table}\[WAVE_COUNT\] = \{{([^;]*)\}};");
            Assert.True(match.Success, $"no table {table}");
            string list = Regex.Replace(match.Groups[1].Value, @"float2|[(){}]", " ");
            return list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(n => n.Length > 0).Select(n => float.Parse(n, CultureInfo.InvariantCulture)).ToArray();
        }

        [Fact]
        public void The_waves_the_strikes_are_timed_by_are_the_waves_that_are_drawn()
        {
            string sea = Repository.Shader("Sea.fx");
            Assert.Equal(SeaSwell.GRAVITY, Constant(sea, "GRAVITY"));
            Assert.Equal(SeaSwell.Directions.SelectMany(d => new[] { d.X, d.Y }), Numbers(sea, "WAVE_DIR"));
            Assert.Equal(SeaSwell.Lengths, Numbers(sea, "WAVE_LEN"));
            Assert.Equal(SeaSwell.Amplitudes, Numbers(sea, "WAVE_AMP"));
            Assert.Equal(SeaSwell.Phases, Numbers(sea, "WAVE_PHASE"));
            Assert.Equal(SeaSwell.WAVES, SeaSwell.Lengths.Length);

            //What a grid of the cell carries of each wave, the shader's own line
            Assert.Contains("GridCell > 0.0 ? saturate((wavelength / GridCell - 2.0) * 0.5) : 1.0", sea);
        }

        /// <summary>The swell ran against the wind its own spray and the yacht's sails go by, and nothing showed it until there
        /// was a wall for it to strike: the sign of the time in the phase.</summary>
        [Fact]
        public void The_swell_and_all_that_creeps_on_it_go_with_the_wind()
        {
            string sea = Repository.Shader("Sea.fx");
            Assert.Equal(2, Regex.Matches(sea, @"dot\(d, p0\)\s*-\s*w \* SeaTime").Count);
            Assert.DoesNotMatch(@"\+\s*w \* SeaTime", sea);
            Assert.DoesNotMatch(@"\+\s*WindDirection \* \(?SeaTime", sea);
            Assert.True(Regex.Matches(sea, @"-\s*WindDirection \* \(?SeaTime").Count >= 4, "the chop, the streaks, the shore's lace and the wall's foam");

            Assert.True(Vector2.Dot(SeaSwell.Heading(0), Wind) > 0.99f, "the dominant swell runs down the wind");
            for (int i = 0; i < SeaSwell.WAVES; i++) Assert.True(Vector2.Dot(SeaSwell.Heading(i), Wind) > 0f, $"wave {i} runs against the wind");
        }

        [Fact]
        public void The_strikes_at_a_second_are_the_same_however_the_clock_got_there()
        {
            static BreakerStrike[] At(BreakerStrikes strikes, float time)
            {
                strikes.Advance(time);
                return Enumerable.Range(0, strikes.Count).Select(i => strikes[i]).ToArray();
            }

            foreach (float time in new[] { 12.3f, 61.7f, 903.04f })
            {
                BreakerStrikes fast = Strikes(), slow = Strikes(), back = Strikes();
                for (float t = time - 9f; t < time; t += 1f / 144f) fast.Advance(t);
                for (float t = time - 9f; t < time; t += 0.71f) slow.Advance(t);
                back.Advance(time + 40f);

                BreakerStrike[] expected = At(Strikes(), time);
                Assert.NotEmpty(expected);
                Assert.Equal(expected, At(fast, time));
                Assert.Equal(expected, At(slow, time));
                Assert.Equal(expected, At(back, time));
                Assert.All(expected, strike => Assert.InRange(time - strike.Time, 0f, BreakerStrikes.LIFE));
            }
        }

        [Fact]
        public void Every_side_is_struck_and_the_weather_side_harder()
        {
            const float seconds = 1200f;
            List<BreakerStrike> all = Over(seconds);

            float weather = all.Where(s => Vector2.Dot(BreakerStrikes.Outward(s.Bearing), Wind) < -0.5f).Average(s => Height(s));
            float lee = all.Where(s => Vector2.Dot(BreakerStrikes.Outward(s.Bearing), Wind) > 0.5f).Average(s => Height(s));
            Assert.True(weather > lee * 1.2f, $"weather {weather:F1}, lee {lee:F1}");

            //Twelve stretches of the wall, every one of them with water over the rim several times a minute
            for (int i = 0; i < 12; i++)
            {
                Vector2 middle = BreakerStrikes.Outward(i * MathHelper.TwoPi / 12f);
                int over = all.Count(s => Vector2.Dot(BreakerStrikes.Outward(s.Bearing), middle) > MathF.Cos(MathHelper.Pi / 12f) && Height(s) > RIM);
                Assert.True(over / (seconds / 60f) > 5f, $"stretch {i}: {over / (seconds / 60f):F1} a minute over the rim");
            }
        }

        /// <summary>Water goes up where a crest meets the stone, not on some beat of its own.</summary>
        [Fact]
        public void A_strike_is_a_crest_at_the_wall()
        {
            List<BreakerStrike> all = Over(300f);
            int standing = all.Count(s => Swell(s.Bearing, s.Time) > 0f);
            Assert.True(standing > all.Count * 0.97f, $"{standing} of {all.Count} strikes are made by water over the mean level");
        }

        [Fact]
        public void A_strike_is_kept_until_its_last_drop_is_down()
        {
            string shader = Repository.Shader("Breakers.fx");
            Match drops = Regex.Match(shader, @"lerp\(0\.55, ([0-9.]+), roll\.y\), isDrop\)");
            Match late = Regex.Match(shader, @"strike\.y - ([0-9.]+) \* abs\(along\) - ([0-9.]+) \* roll\.w");
            Assert.True(drops.Success && late.Success, "Breakers.fx no longer states the drops' share and the lateness as this reads them");
            float Read(Group g) => float.Parse(g.Value, CultureInfo.InvariantCulture);

            foreach (float height in new[] { BreakerStrikes.LOWEST, BreakerStrikes.HIGHEST })
            {
                var strike = new BreakerStrike { Speed = MathF.Sqrt(2f * SeaSwell.GRAVITY * height) };
                float last = 2f * Read(drops.Groups[1]) * strike.Speed / SeaSwell.GRAVITY + Read(late.Groups[1]) + Read(late.Groups[2]);
                Assert.Equal(last, strike.Life, 3);
                Assert.True(strike.Life <= BreakerStrikes.LIFE);
            }

            BreakerStrikes strikes = Strikes();
            for (float t = 10f; t < 1200f; t += 0.5f)
            {
                strikes.Advance(t);
                Assert.True(strikes.Count < BreakerStrikes.CAPACITY, $"at {t} s the oldest strikes are dropped while their water is up");
            }
        }

        /// <summary>
        /// The owner's ask: the water is to be noticed from the play view. Lenses where the game stands them, all round the
        /// island: something goes up over the far rim, high enough to stand against the sky, most of the time.
        /// </summary>
        [Fact]
        public void A_player_sees_the_water_go_up_behind_the_island()
        {
            foreach ((Vector3 lens, Vector3 ahead) in PlayLenses())
            {
                BreakerStrikes strikes = Strikes();
                int shown = 0, frames = 0;
                for (float t = 10f; t < 250f; t += 0.5f, frames++)
                    if (Gathered(strikes, t, lens, GroundedPart.BehindArena).Any(s => s.Off(lens, ahead) < 30f && s.Height > RIM + 1.1f)) shown++;
                Assert.True(shown > frames * 0.65f, $"lens {lens}: {shown} of {frames}");
            }
        }

        /// <summary>And it must cover neither the cluster nor the aim: what is drawn over the arena stands at the frame's edges.</summary>
        [Fact]
        public void Nothing_goes_up_between_the_player_and_the_arena()
        {
            foreach ((Vector3 lens, Vector3 ahead) in PlayLenses())
            {
                BreakerStrikes strikes = Strikes();
                for (float t = 10f; t < 130f; t += 0.5f)
                    foreach (Drawn s in Gathered(strikes, t, lens, GroundedPart.BeforeArena).Where(s => s.Seen > 0.02f))
                        Assert.True(s.Off(lens, ahead) > 18f, $"lens {lens}, {t} s: a strike {s.Off(lens, ahead):F0} degrees off the arena's axis");
            }
        }

        [Fact]
        public void Every_strike_is_drawn_once_the_farthest_first()
        {
            Random random = new(1267);
            BreakerStrikes strikes = Strikes();
            for (int i = 0; i < 1_500; i++)
            {
                float time = 10f + i * 0.37f;
                Vector3 lens = new(random.NextSingle() * 160f - 80f, random.NextSingle() * 60f - 10f, random.NextSingle() * 160f - 80f);
                Drawn[] behind = Gathered(strikes, time, lens, GroundedPart.BehindArena), before = Gathered(strikes, time, lens, GroundedPart.BeforeArena);

                float[] up = Enumerable.Range(0, strikes.Count).Select(k => strikes[k])
                    .Where(s => time - s.Time <= s.Life && Vector3.Distance(Foot(s.Bearing), lens) > SeaBreakers.NEAR_BLIND).Select(s => s.Bearing).Order().ToArray();
                if (behind.Length < SeaBreakers.MAX_DRAWN) Assert.Equal(up, behind.Concat(before).Select(s => s.Bearing).Order());

                foreach (Drawn[] drawn in new[] { behind, before, Gathered(strikes, time, lens, GroundedPart.All) })
                    for (int k = 1; k < drawn.Length; k++)
                        Assert.True(Vector3.Distance(Foot(drawn[k - 1].Bearing), lens) >= Vector3.Distance(Foot(drawn[k].Bearing), lens) - 1e-3f, $"lens {lens}: strike {k} is drawn too late");
            }
        }

        /// <summary>With room for a few, the newest are drawn: the oldest have the least of their water left in the air.</summary>
        [Fact]
        public void Past_what_one_draw_holds_the_oldest_go()
        {
            BreakerStrikes strikes = Strikes();
            strikes.Advance(40f);
            Vector3 lens = new(0f, 90f, 0f);
            Vector4[] registers = new Vector4[2 * 5];
            int count = SeaBreakers.Gather(strikes, 40f, lens, GroundedPart.All, registers, new float[5]);

            float[] newest = Enumerable.Range(0, strikes.Count).Select(i => strikes[i]).Where(s => 40f - s.Time <= s.Life).Take(5).Select(s => s.Bearing).Order().ToArray();
            Assert.Equal(5, count);
            Assert.Equal(newest, Enumerable.Range(0, 5).Select(i => registers[2 * i].X).Order());
        }

        /// <summary>
        /// The troughs fall under the platform's foot, where the far horizon used to show under the stone, and the rock the
        /// platform stands on reaches lower than any of them. A crest run up the wall stays under the top.
        /// </summary>
        [Fact]
        public void The_water_at_the_wall_stays_on_the_stone()
        {
            float deepest = 0f, highest = 0f;
            for (int j = 0; j < 60; j++)
                for (float t = 0f; t < 1500f; t += 0.5f)
                {
                    float height = Swell(j * MathHelper.TwoPi / 60f, t);
                    deepest = MathF.Min(deepest, height);
                    highest = MathF.Max(highest, height);
                }

            Assert.True(deepest < ArenaIsland.TOP_Y - ArenaIsland.EDGE_HEIGHT - Config.LevelY, $"deepest {deepest:F2}: the platform's foot is never uncovered, and the rock under it has no work");
            Assert.True(deepest - Config.ChopAmplitude > 0.5f - SeaBreakers.STACK_DEPTH, $"deepest {deepest:F2}");
            Assert.True(highest * (1f + Config.WallRunUp) + Config.ChopAmplitude < RIM - 0.5f, $"highest {highest:F2}, {highest * (1f + Config.WallRunUp):F2} run up, the top at {RIM}");
        }

        [Fact]
        public void The_rock_under_the_platform_stands_inside_it_and_round_the_drain()
        {
            LathePoint[] profile = SeaBreakers.StackProfile(Config.LevelY);
            float foot = ArenaIsland.TOP_Y - ArenaIsland.EDGE_HEIGHT;

            Assert.Equal((profile[0].Radius, profile[0].Y), (profile[^1].Radius, profile[^1].Y));
            Assert.Equal(Config.LevelY - SeaBreakers.STACK_DEPTH, profile.Min(p => p.Y), 3);
            Assert.InRange(profile.Max(p => p.Y), foot + 0.05f, foot + 1f);
            Assert.All(profile, p => Assert.InRange(p.Radius, ArenaIsland.FUNNEL_TOP_RADIUS + 0.1f, ArenaIsland.RADIUS - 0.8f));
            Assert.Equal(0f, profile.Where(p => p.Y > foot - 0.1f).Max(p => p.Wobble));
        }

        [Fact]
        public void The_thrown_water_is_the_same_water_as_the_foam_it_stands_in()
        {
            string sea = Repository.Shader("Sea.fx"), breakers = Repository.Shader("Breakers.fx");
            foreach (string name in new[] { "FOAM_AMBIENT_GAIN", "HAZE_DESATURATION", "GRAVITY" }) Assert.Equal(Constant(sea, name), Constant(breakers, name));
            Assert.Contains($"#define MAX_STRIKES {SeaBreakers.MAX_DRAWN}", breakers);
        }

        /// <summary>
        /// The water writes no depth, so stone drawn after it is painted over every crest that stands before it: the island
        /// showed to its foot under any wave. Each host draws it once, before the water where the water laps it.
        /// </summary>
        [Theory]
        [InlineData("Game", "BS3DGame.Scene.cs")]
        [InlineData("Testbed", "Testbed.Draw.cs")]
        [InlineData("MapEditor", "MapEditor.cs")]
        public void A_host_draws_the_island_before_the_water_that_laps_it(params string[] host)
        {
            string code = Repository.Code(host);
            int asked = code.IndexOf("EnvironmentLapsIsland(_scene)", StringComparison.Ordinal);
            int before = code.IndexOf("if (lapped) _island.DrawIsland(", StringComparison.Ordinal);
            int water = code.IndexOf("_sceneRenderer.DrawEnvironmentBlended(", StringComparison.Ordinal);
            int after = code.IndexOf("if (!lapped) _island.DrawIsland(", StringComparison.Ordinal);

            Assert.True(0 < asked && asked < before && before < water && water < after, $"{asked}, {before}, {water}, {after}");
            Assert.Equal(2, Regex.Matches(code, @"_island\.DrawIsland\(").Count);
        }

        /// <summary>The lagoon is the same shader over a beach: no wall, no run-up, no foam round it.</summary>
        [Fact]
        public void The_lagoon_has_no_wall()
        {
            string lagoon = Repository.Code("BS3DLibs", "Prazsky.Core", "Render", "Scenes", "TropicalBackdrop.cs");
            Assert.DoesNotContain("WallRunUp", lagoon);
            Assert.DoesNotContain("WallFoam", lagoon);
            string sea = Repository.Shader("Sea.fx");
            Assert.Matches(@"(?m)^float WallRunUp;", sea);
            Assert.Matches(@"(?m)^float WallFoam;", sea);
        }

        private readonly record struct Drawn(float Bearing, float Height, float Seen)
        {
            /// <summary>Degrees between where the lens looks and the struck wall, on the level.</summary>
            public float Off(Vector3 lens, Vector3 ahead)
            {
                Vector3 to = Foot(Bearing) - lens;
                to.Y = 0f;
                return MathHelper.ToDegrees(MathF.Acos(Math.Clamp(Vector3.Dot(Vector3.Normalize(to), ahead), -1f, 1f)));
            }
        }

        private static Vector3 Foot(float bearing)
        {
            Vector2 outward = BreakerStrikes.Outward(bearing) * SeaBreakers.WALL_RADIUS;
            return new Vector3(outward.X, ArenaIsland.TOP_Y, outward.Y);
        }

        private static Drawn[] Gathered(BreakerStrikes strikes, float time, Vector3 lens, GroundedPart part)
        {
            Vector4[] registers = new Vector4[2 * SeaBreakers.MAX_DRAWN];
            strikes.Advance(time);
            int count = SeaBreakers.Gather(strikes, time, lens, part, registers, new float[SeaBreakers.MAX_DRAWN]);
            return Enumerable.Range(0, count).Select(i => new Drawn(registers[2 * i].X,
                registers[2 * i].Z * registers[2 * i].Z / (2f * SeaSwell.GRAVITY), registers[2 * i + 1].Z)).ToArray();
        }

        //The game's lens stands 28 to 45 out (GameCameraFit), a little over the island's top, looking in over the arena
        private static IEnumerable<(Vector3 Lens, Vector3 Ahead)> PlayLenses()
        {
            foreach (float far in new[] { 28f, 33f, 39f, 45f })
                for (int i = 0; i < 12; i++)
                {
                    Vector2 out_ = BreakerStrikes.Outward(i * MathHelper.TwoPi / 12f);
                    yield return (new Vector3(out_.X * far, -7.4f, out_.Y * far), new Vector3(-out_.X, 0f, -out_.Y));
                }
        }
    }
}
