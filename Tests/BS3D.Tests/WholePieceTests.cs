using Prazsky.BS3D.Levels;
using BS3D.Tools.MusicBake;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// A recording's kind and a whole piece's rules (#1431), on <c>Tools/MusicBake</c>'s own sources: what a sidecar says, what
    /// the bake cuts and fades, and what it refuses. That the refusals reach the tool's exit code is CI's to see
    /// (<c>--gate-scale</c> in <c>build.yml</c>).
    /// </summary>
    public sealed class WholePieceTests : IDisposable
    {
        private const int RATE = 48000;

        private readonly TempDirectory _temp = new();

        public void Dispose() => _temp.Dispose();

        #region The sidecar

        private RecordingSidecar Read(string json)
        {
            string path = Path.Combine(_temp.Path, "theme-test.json");
            File.WriteAllText(path, json);
            return RecordingSidecar.Read(path);
        }

        [Fact]
        public void A_recording_is_a_loop_unless_its_sidecar_says_piece()
        {
            Assert.Equal(default, RecordingSidecar.Read(Path.Combine(_temp.Path, "none.json")));
            Assert.Equal(default, RecordingSidecar.Read(null));
            Assert.Equal(default, Read("{}"));
            Assert.Equal(default, Read("""{ "bake": {} }"""));
            Assert.Equal(default, Read("""{ "piece": true }"""));
            Assert.False(Read("""{ "bake": { "piece": false } }""").IsPiece);

            RecordingSidecar piece = Read("""{ "bake": { "piece": true, "trim_db": -1.5 } }""");
            Assert.True(piece.IsPiece);
            Assert.Equal(-1.5, piece.TrimDb);
            Assert.Null(piece.KindProblem);
        }

        [Theory]
        [InlineData("""{ "bake": { "piece": "yes" } }""")]
        [InlineData("""{ "bake": { "piece": 1 } }""")]
        [InlineData("""{ "bake": { "piece": null } }""")]
        [InlineData("""{ "bake": { "piece": true }""")]
        public void A_kind_that_cannot_be_read_is_a_problem_and_never_a_guess(string json)
        {
            RecordingSidecar read = Read(json);

            Assert.NotNull(read.KindProblem);
            Assert.False(read.IsPiece);
        }

        [Fact]
        public void A_trim_that_is_no_cut_is_ignored_and_said()
        {
            Assert.Equal(-1.0, Read("""{ "bake": { "trim_db": -1.0 } }""").TrimDb);

            RecordingSidecar boost = Read("""{ "bake": { "piece": true, "trim_db": 2 } }""");
            Assert.Equal(0, boost.TrimDb);
            Assert.NotNull(boost.TrimProblem);
            Assert.True(boost.IsPiece);
        }

        /// <summary>
        /// A piece copied without its sidecar meets the sidecar of the loop it replaces, which names that loop's length: nothing
        /// else in the tool would tell the two apart, since the default is a loop.
        /// </summary>
        [Fact]
        public void A_recording_that_is_not_as_long_as_its_sidecars_loop_is_refused()
        {
            RecordingSidecar loop = Read("""{ "loop_seconds": 154.3 }""");
            Assert.False(loop.IsPiece);
            Assert.Null(loop.LengthProblem(154.35));
            Assert.Null(loop.LengthProblem(154.25));
            Assert.NotNull(loop.LengthProblem(95));
            Assert.NotNull(loop.LengthProblem(239.8));
            Assert.Equal(154.3, Read("""{ "loop_seconds": 154.3, "bake": { "trim_db": -1 } }""").LoopSeconds);

            //A piece has a band of its own, and a sidecar that names no length cannot be asked
            Assert.Null(Read("""{ "loop_seconds": 154.3, "bake": { "piece": true } }""").LengthProblem(95));
            Assert.Null(Read("""{ "loop_log": "24 bars" }""").LengthProblem(95));
        }

        #endregion

        #region What the bake does to a piece

        //A tone of the given length with silence before and after it, interleaved stereo
        private static float[] Tone(double before, double seconds, double after)
        {
            int from = (int)(before * RATE), to = from + (int)(seconds * RATE), frames = to + (int)(after * RATE);
            float[] mix = new float[frames * 2];
            for (int f = from; f < to; f++) mix[f * 2] = mix[f * 2 + 1] = 0.5f * MathF.Cos((f - from) * 0.05f);
            return mix;
        }

        private static byte[] Pcm(float[] mix)
        {
            byte[] pcm = new byte[mix.Length * 2];
            for (int i = 0; i < mix.Length; i++) BitConverter.TryWriteBytes(pcm.AsSpan(i * 2), (short)(mix[i] * 32767));
            return pcm;
        }

        [Fact]
        public void The_silence_round_a_piece_is_cut_and_a_margin_left()
        {
            (int start, int end) = WholePiece.Sounding(Tone(2, 3, 4), RATE, 0.001);

            Assert.InRange(start / (double)RATE, 2 - WholePiece.SILENCE_MARGIN_SECONDS - 0.011, 2 - WholePiece.SILENCE_MARGIN_SECONDS + 0.001);
            Assert.InRange(end / (double)RATE, 5 + WholePiece.SILENCE_MARGIN_SECONDS - 0.001, 5 + WholePiece.SILENCE_MARGIN_SECONDS + 0.011);

            //Nothing to cut, and nothing at all
            Assert.Equal((0, 3 * RATE), WholePiece.Sounding(Tone(0, 3, 0), RATE, 0.001));
            Assert.Equal((0, 0), WholePiece.Sounding(new float[RATE], RATE, 0.001));
        }

        [Fact]
        public void A_piece_faded_at_its_edges_passes_the_edge_gate_and_an_unfaded_one_is_refused()
        {
            float[] mix = Tone(0, 1, 0);
            Assert.Contains("REFUSED", WholePiece.EdgeRefusal("loud", Pcm(mix), WholePiece.EDGE_LIMIT));

            float middle = mix[RATE];
            WholePiece.FadeEdges(mix, RATE);
            Assert.Null(WholePiece.EdgeRefusal("faded", Pcm(mix), WholePiece.EDGE_LIMIT));
            Assert.Equal((0.0, 0.0), WholePiece.Edges(Pcm(mix)));
            Assert.Equal(middle, mix[RATE]);

            //Each edge alone is enough to refuse
            float[] start = Tone(0, 1, 0.5), end = Tone(0.5, 1, 0);
            Assert.NotNull(WholePiece.EdgeRefusal("start", Pcm(start), WholePiece.EDGE_LIMIT));
            Assert.NotNull(WholePiece.EdgeRefusal("end", Pcm(end), WholePiece.EDGE_LIMIT));
        }

        [Fact]
        public void A_piece_is_about_ninety_seconds_and_rather_longer_than_shorter()
        {
            foreach (double seconds in new[] { WholePiece.SHORTEST_SECONDS, 90, 95, WholePiece.LONGEST_SECONDS })
            {
                Assert.Null(WholePiece.TooShortRefusal("piece", seconds, WholePiece.SHORTEST_SECONDS));
                Assert.Null(WholePiece.TooLongRefusal("piece", seconds, WholePiece.LONGEST_SECONDS));
            }

            Assert.Contains("REFUSED", WholePiece.TooShortRefusal("piece", 60, WholePiece.SHORTEST_SECONDS));
            Assert.Contains("REFUSED", WholePiece.TooLongRefusal("piece", 240, WholePiece.LONGEST_SECONDS));
            Assert.True(WholePiece.LONGEST_SECONDS - 90 > 90 - WholePiece.SHORTEST_SECONDS);
        }

        #endregion

        #region The committed sidecars

        /// <summary>
        /// Which recordings may be pieces (the owner, 2026-12-29): the campaign's. The Extras' own families, the menu and the pause
        /// stay loops, and a piece's sidecar says nothing of a cut, since a leftover field would tell the next reader it is a loop.
        /// </summary>
        [Fact]
        public void Only_the_campaigns_recordings_are_pieces_and_none_carries_a_loops_fields()
        {
            HashSet<string> campaign = CampaignFamilies();
            List<string> faults = new();

            foreach (string path in Directory.GetFiles(Repository.Find("Research", "AI-Music"), "theme-*.json"))
                faults.AddRange(Faults(path, campaign));

            Assert.True(faults.Count == 0, string.Join(Environment.NewLine, faults));
        }

        [Fact]
        public void The_check_of_the_sidecars_fires_on_each_fault()
        {
            HashSet<string> campaign = CampaignFamilies();
            Assert.Equal(7, campaign.Count);
            Assert.DoesNotContain("magma", campaign);

            string[] Of(string name, string json)
            {
                string path = Path.Combine(_temp.Path, name);
                File.WriteAllText(path, json);
                return Faults(path, campaign).ToArray();
            }

            Assert.Empty(Of("theme-bloom.json", """{ "bake": { "piece": true } }"""));
            Assert.Empty(Of("theme-magma.json", """{ "loop_seconds": 60 }"""));
            Assert.Single(Of("theme-magma.json", """{ "bake": { "piece": true } }"""));
            Assert.Single(Of("theme-menu.json", """{ "bake": { "piece": true } }"""));
            Assert.Single(Of("theme-bloom.json", """{ "loop_seconds": 60, "bake": { "piece": true } }"""));
            Assert.Single(Of("theme-bloom.json", """{ "bake": { "piece": true }, "recut": "from the first 73.5 s" }"""));
            Assert.Single(Of("theme-bloom.json", """{ "bake": { "piece": true }, "rotated": { "bars": 1, "frames": 66131 } }"""));
            Assert.Single(Of("theme-bloom.json", """{ "bake": { "piece": "true" } }"""));
        }

        private static IEnumerable<string> Faults(string path, HashSet<string> campaign)
        {
            string track = Path.GetFileNameWithoutExtension(path)["theme-".Length..];
            RecordingSidecar sidecar = RecordingSidecar.Read(path);

            if (sidecar.KindProblem != null) yield return $"{track}: {sidecar.KindProblem}";
            if (!sidecar.IsPiece) yield break;

            string family = track.Split('-')[0];
            if (!campaign.Contains(family)) yield return $"{track} is a whole piece, and no campaign level plays '{family}'";

            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
            foreach (JsonProperty field in doc.RootElement.EnumerateObject())
                if (field.Name.StartsWith("loop", StringComparison.Ordinal) || field.Name is "recut" or "rotated")
                    yield return $"{track} is a whole piece and carries '{field.Name}'";
        }

        private static HashSet<string> CampaignFamilies()
        {
            LevelSet set = LevelSet.Load(Path.Combine(Shipped.LevelsDirectory, LevelSet.DefaultFileName));
            return Enumerable.Range(0, set.CampaignCount)
                .Select(i => Level.Load(set.ResolvePath(i)).Music.Split('-')[0])
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        #endregion
    }
}
