using Prazsky.BS3D.Physics;
using Prazsky.Core.Render;
using System;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The owner's rule of #1427: the graphics quality tier changes what is drawn and never what is played. Held as far as a
    /// test without a device can hold it, for the one thing that broke it: the wind on the hanging cluster, which High and
    /// Ultra had in the simulation and the other tiers did not. What decides a session's wind takes no tier and answers none
    /// without the testing word, and the tier's table has nothing to say about it.
    /// </summary>
    public class TierNeverPlaysTests
    {
        private static readonly SceneKind[] SCENES = Enum.GetValues<SceneKind>();

        [Fact]
        public void No_scene_has_a_wind_on_the_cluster_unless_the_testing_word_asks()
        {
            Assert.Equal(21, SCENES.Length);

            foreach (SceneKind scene in SCENES)
            {
                Assert.Equal(WindField.None, SceneWind.ForSession(scene, null, null));
                Assert.Equal(WindField.None, SceneWind.ForSession(scene, null, 0f));
            }
        }

        [Fact]
        public void The_testing_word_hangs_a_level_in_the_table_times_its_scale()
        {
            foreach (SceneKind scene in SCENES)
            {
                Assert.Equal(SceneWind.Strength(scene) * SceneWind.MASTER_SCALE, SceneWind.ForSession(scene, null, 1f).Strength, 5);
                Assert.Equal(SceneWind.Strength(scene) * SceneWind.MASTER_SCALE * 2f, SceneWind.ForSession(scene, null, 2f).Strength, 5);
            }

            //The table is still one: most scenes have air in it, and the windiest the campaign plays is the mountains
            Assert.Equal(14, SCENES.Count(scene => SceneWind.ForSession(scene, null, 1f).Strength > 0f));
            Assert.Equal(0.16f, SceneWind.ForSession(SceneKind.Mountain, null, 1f).Strength, 5);
        }

        [Fact]
        public void What_decides_the_wind_is_not_told_the_tier()
        {
            MethodInfo decision = typeof(SceneWind).GetMethod(nameof(SceneWind.ForSession), BindingFlags.Static | BindingFlags.NonPublic);
            Assert.Equal(new[] { typeof(SceneKind), typeof(SceneRenderer), typeof(float?) },
                decision.GetParameters().Select(parameter => parameter.ParameterType));

            //And it is the session's one source: handed on by the host as it stands, and taken by nothing else
            string wind = Repository.Text("Game", "SceneWind.cs");
            Assert.DoesNotMatch(@"\bQualityLevel\b|\bPresets\b|DropsSceneDetail", wind);
            Assert.Contains("internal Prazsky.BS3D.Physics.WindField SessionWind(float? testingScale) => SceneWind.ForSession(_scene, _sceneRenderer, testingScale);",
                Repository.Text("Game", "BS3DGame.Scene.cs"));
            string physics = Repository.Text("Game", "Screens", "GameplayScreen.Physics.cs");
            Assert.Equal("_wind = _run.Benchmark ? Prazsky.BS3D.Physics.WindField.None : Game.SessionWind(_test.WindScale);",
                Assert.Single(Regex.Matches(physics, @"\b_wind = [^;]*;")).Value);
        }

        [Fact]
        public void The_tiers_table_has_nothing_that_names_the_wind()
        {
            const BindingFlags ALL = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            string[] names = typeof(QualityPreset).GetMembers(ALL).Select(member => member.Name)
                .Concat(typeof(QualityPreset).GetConstructors(ALL).SelectMany(made => made.GetParameters()).Select(parameter => parameter.Name))
                .ToArray();

            //The table is read: the frame round a city's window is in it, and is no wind
            Assert.Contains(nameof(QualityPreset.WindowFrameWidth), names);
            Assert.DoesNotContain(names, name => Regex.IsMatch(name, "wind(?!ow)", RegexOptions.IgnoreCase));
        }

        /// <summary>
        /// An attempt hung in the testing wind is not the level every player plays, so it is marked before its start is counted
        /// and hands nothing to the boards (<c>ExtrasWiringTests</c> hold that every door asks <c>KeptOffline</c>).
        /// </summary>
        [Fact]
        public void An_attempt_in_the_testing_wind_is_kept_off_the_boards_from_its_start()
        {
            string session = Repository.Text("Game", "Screens", "GameplayScreen.Session.cs");
            int mark = session.IndexOf("_run.TestingWind = _test.WindScale > 0f && !_benchmarkNext;", StringComparison.Ordinal);
            int started = session.IndexOf("Game.Stats?.Started(", StringComparison.Ordinal);

            Assert.True(mark > 0, "BuildLevel no longer marks an attempt under wind=");
            Assert.True(started > mark, "the start is counted before the attempt is marked");
        }
    }
}
