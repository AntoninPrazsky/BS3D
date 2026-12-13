using Prazsky.BS3D.Levels;
using Prazsky.Core.Render;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// What the front end's preview map may hang over the scene on screen (#1371, the owner's ruling of 2026-12-13): a level of
    /// that scene's chapter, cleared, skipped or at least started, and on a fresh profile the level New Game opens. A scene with
    /// nothing played hangs nothing. Over the shipped campaign, since the chapter-to-scene mapping is read off its files.
    /// </summary>
    public class MenuPreviewPoolTests
    {
        private static readonly LevelSet SET = LevelSet.Load(Path.Combine(Shipped.LevelsDirectory, LevelSet.DefaultFileName));

        private static readonly List<(int First, SceneKind Scene)> CHAPTERS = SET.ChapterScenes();

        private static int First(string chapter) => Enumerable.Range(0, SET.Count).First(i => SET.BlockName(i) == chapter);

        private static SceneKind SceneOf(string chapter) => CHAPTERS.Single(c => c.First == First(chapter)).Scene;

        private static List<int> Pool(PlayerProgress progress, SceneKind scene, bool unlockAll = false)
        {
            var pool = new List<int>();
            new CampaignRules(SET, progress, unlockAll).MenuPreviewPool(CHAPTERS, scene, pool);
            return pool;
        }

        private static PlayerProgress MeadowCleared()
        {
            var progress = new PlayerProgress();
            SET.BlockRange(First("The Meadow"), out int first, out int last);
            for (int i = first; i <= last; i++) progress.Record(SET.Levels[i].File, score: 1000, stars: 3);
            return progress;
        }

        [Fact]
        public void A_fresh_profile_hangs_the_level_New_Game_opens_and_only_in_its_scene()
        {
            var fresh = new PlayerProgress();

            Assert.Equal([CampaignRules.NEW_GAME_LEVEL], Pool(fresh, SceneOf("The Meadow")));
            Assert.Empty(Pool(fresh, SceneOf("The Arcade")));

            //And the launch opens on that scene: the one chapter with something to hang
            var rules = new CampaignRules(SET, fresh);
            Assert.Equal([First("The Meadow")], CHAPTERS.Where(c => rules.ChapterHasPreview(c.First)).Select(c => c.First));
        }

        [Fact]
        public void The_Gallery_hangs_only_the_one_level_started_there_and_never_the_next_unplayed()
        {
            PlayerProgress progress = MeadowCleared();
            int started = First("The Gallery") + 1;
            progress.RecordStart(SET.Levels[started].File);

            Assert.Equal([started], Pool(progress, SceneOf("The Gallery")));

            //The Gallery's first level is unlocked (the frontier) and was never played: today's rule hung it, this one does not
            Assert.True(new CampaignRules(SET, progress).IsLevelUnlocked(First("The Gallery")));
            Assert.DoesNotContain(First("The Gallery"), Pool(progress, SceneOf("The Gallery")));

            //The Meadow's scene keeps the Meadow's ten
            SET.BlockRange(First("The Meadow"), out int first, out int last);
            Assert.Equal(Enumerable.Range(first, last - first + 1), Pool(progress, SceneOf("The Meadow")));
        }

        [Fact]
        public void A_scene_whose_chapter_has_nothing_played_and_a_scene_no_chapter_uses_hang_no_map()
        {
            PlayerProgress progress = MeadowCleared();
            progress.RecordStart(SET.Levels[First("The Gallery")].File);

            Assert.Empty(Pool(progress, SceneOf("The Arcade")));

            //The sea is a scene no chapter is played in
            Assert.DoesNotContain(CHAPTERS, c => c.Scene == SceneKind.Sea);
            Assert.Empty(Pool(progress, SceneKind.Sea));

            //And the launch draws only the two chapters played
            var rules = new CampaignRules(SET, progress);
            Assert.Equal([First("The Meadow"), First("The Gallery")],
                CHAPTERS.Where(c => rules.ChapterHasPreview(c.First)).Select(c => c.First));
        }

        [Fact]
        public void A_skip_counts_as_played_and_the_debug_unlock_opens_every_level_of_the_scene()
        {
            PlayerProgress progress = MeadowCleared();
            progress.Skip(SET.Levels[First("The Gallery")].File);
            Assert.Equal([First("The Gallery")], Pool(progress, SceneOf("The Gallery")));

            SET.BlockRange(First("The Arcade"), out int first, out int last);
            Assert.Equal(Enumerable.Range(first, last - first + 1), Pool(new PlayerProgress(), SceneOf("The Arcade"), unlockAll: true));
        }

        [Fact]
        public void A_start_is_not_progress()
        {
            var progress = new PlayerProgress();
            progress.RecordStart(SET.Levels[0].File);
            var rules = new CampaignRules(SET, progress);

            Assert.True(rules.HasPlayed);
            Assert.False(rules.HasProgress);
            Assert.False(rules.IsLevelUnlocked(1));
            Assert.Equal([0], Pool(progress, SceneOf("The Meadow")));
        }

        [Fact]
        public void A_start_is_saved_round_trips_and_a_save_without_one_writes_no_key()
        {
            string folder = Path.Combine(Path.GetTempPath(), "bs3d-started-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string path = Path.Combine(folder, "Progress.json");

                PlayerProgress progress = PlayerProgress.Load(path);
                progress.Record("Pennant.json", 1000, 1);
                progress.Save();
                Assert.DoesNotContain("started", File.ReadAllText(path));

                Assert.True(progress.RecordStart("Heart.json"));
                Assert.False(progress.RecordStart("Heart.json"));
                progress.Save();

                using (JsonDocument json = JsonDocument.Parse(File.ReadAllText(path)))
                    Assert.Equal(["Heart.json"], json.RootElement.GetProperty("started").EnumerateArray().Select(e => e.GetString()));

                PlayerProgress loaded = PlayerProgress.Load(path);
                Assert.True(loaded.WasStarted("Heart.json"));
                Assert.False(loaded.WasStarted("Pennant.json"));

                loaded.Reset();
                Assert.False(loaded.WasStarted("Heart.json"));
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }
}
