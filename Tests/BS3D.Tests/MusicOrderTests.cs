using BS3D.Audio;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The order a family's recordings play in (#1270). A level plays the recording at its place in its chapter, so the
    /// order is which level hears what: these hold the standing order (the bare file, then by name), the two orders the
    /// game states, and that a stated order names only recordings that are shipped.
    /// </summary>
    public class MusicOrderTests
    {
        private static string MusicDirectory => Path.Combine(Path.GetDirectoryName(Shipped.LevelsDirectory), "Music");

        /// <summary>The shipped recordings of one family, as stems, in the order the game plays them.</summary>
        private static List<string> ShippedOrder(string family)
        {
            List<string> files = Directory.GetFiles(MusicDirectory, "*.ogg")
                .Where(file =>
                {
                    string stem = Path.GetFileNameWithoutExtension(file);
                    int dash = stem.IndexOf('-');
                    return string.Equals(dash < 0 ? stem : stem.Substring(0, dash), family, StringComparison.OrdinalIgnoreCase);
                })
                .ToList();

            MusicOrder.Sort(family, files);
            return files.Select(Path.GetFileNameWithoutExtension).ToList();
        }

        [Fact]
        public void AFamilyThatStatesNoOrderOpensOnItsBareFileAndFollowsByName()
        {
            Assert.False(MusicOrder.STATED.ContainsKey("ember"), "this test needs a family without a stated order");

            //As the folder lists them: an ordinal sort puts the dashed names before the bare one
            List<string> files = new() { "ember-surf.ogg", "ember-punk-02.ogg", "ember.ogg", "ember-garage.ogg", "ember-punk-01.ogg" };
            MusicOrder.Sort("ember", files);

            Assert.Equal(new[] { "ember.ogg", "ember-garage.ogg", "ember-punk-01.ogg", "ember-punk-02.ogg", "ember-surf.ogg" }, files);
        }

        [Fact]
        public void PathsSortAsTheirFileNamesDo()
        {
            string folder = Path.Combine("some", "Music");
            List<string> paths = new() { Path.Combine(folder, "neon-fm.ogg"), Path.Combine(folder, "neon-cyber.ogg"), Path.Combine(folder, "neon.ogg") };
            List<string> names = paths.Select(Path.GetFileName).ToList();

            MusicOrder.Sort("neon", paths);
            MusicOrder.Sort("neon", names);

            Assert.Equal(names, paths.Select(Path.GetFileName));
        }

        /// <summary>The owner's note of 2026-11-28: Pastoral is the Meadow's first recording; the main theme follows it.</summary>
        [Fact]
        public void TheMeadowOpensOnPastoralAndItsMainThemeFollows()
        {
            List<string> order = ShippedOrder("bloom");

            Assert.Equal("bloom-pastoral", order[0]);
            Assert.Equal("bloom", order[1]);

            //What the stated order leaves out follows by name
            List<string> rest = order.Skip(2).ToList();
            Assert.Equal(rest.OrderBy(stem => stem, StringComparer.Ordinal), rest);
        }

        /// <summary>
        /// The Arcade's family holds two renders of one French house brief, an italo and a nu-disco (#1270): by name the
        /// two renders would play on consecutive levels, and the three disco grooves after them on the chapter's last.
        /// </summary>
        [Fact]
        public void NoTwoDiscoGroovesOfTheArcadePlayOnConsecutiveLevels()
        {
            List<string> order = ShippedOrder("neon");
            string[] disco = { "neon-frenchhouse-01", "neon-frenchhouse-02", "neon-italo", "neon-nudisco" };

            foreach (string stem in disco) Assert.Contains(stem, order);
            Assert.Equal("neon", order[0]);

            for (int i = 1; i < order.Count; i++)
                Assert.False(disco.Contains(order[i - 1]) && disco.Contains(order[i]),
                    $"{order[i - 1]} and {order[i]} play on consecutive levels");
        }

        /// <summary>
        /// A stated order names shipped recordings of its own family, each once. One that is not on disk would be passed
        /// over in silence and the chapter would open on something else than the list says.
        /// </summary>
        [Fact]
        public void EveryStatedRecordingIsShippedAndNamedOnce()
        {
            List<string> faults = new();

            foreach ((string family, string[] stated) in MusicOrder.STATED)
            {
                foreach (string stem in stated)
                {
                    if (!string.Equals(stem, family, StringComparison.OrdinalIgnoreCase)
                        && !stem.StartsWith(family + "-", StringComparison.OrdinalIgnoreCase))
                        faults.Add($"'{family}' states '{stem}', a recording of another family");

                    if (!File.Exists(Path.Combine(MusicDirectory, stem + ".ogg")))
                        faults.Add($"'{family}' states '{stem}', which is not in Game/Music");
                }

                foreach (IGrouping<string, string> twice in stated.GroupBy(stem => stem, StringComparer.OrdinalIgnoreCase).Where(group => group.Count() > 1))
                    faults.Add($"'{family}' states '{twice.Key}' {twice.Count()} times");

                //And the stated ones lead the family in the stated order
                List<string> order = ShippedOrder(family);
                if (!order.Take(stated.Length).SequenceEqual(stated, StringComparer.OrdinalIgnoreCase))
                    faults.Add($"'{family}' plays {string.Join(", ", order.Take(stated.Length))}, not the stated {string.Join(", ", stated)}");
            }

            Assert.True(faults.Count == 0, string.Join(Environment.NewLine, faults));
        }
    }
}
