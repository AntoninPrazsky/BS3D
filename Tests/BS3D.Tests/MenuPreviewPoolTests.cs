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
        public void The_Coil_hangs_only_the_one_level_started_there_and_never_the_next_unplayed()
        {
            PlayerProgress progress = MeadowCleared();
            int started = First("The Coil") + 1;
            progress.RecordStart(SET.Levels[started].File);

            Assert.Equal([started], Pool(progress, SceneOf("The Coil")));

            //The Coil's first level is unlocked (the frontier) and was never played: the old rule hung it, this one does not
            Assert.True(new CampaignRules(SET, progress).IsLevelUnlocked(First("The Coil")));
            Assert.DoesNotContain(First("The Coil"), Pool(progress, SceneOf("The Coil")));

            //The Meadow's scene keeps the Meadow's ten
            SET.BlockRange(First("The Meadow"), out int first, out int last);
            Assert.Equal(Enumerable.Range(first, last - first + 1), Pool(progress, SceneOf("The Meadow")));
        }

        [Fact]
        public void An_Extras_level_that_was_started_hangs_over_its_scene_like_any_other_and_an_unplayed_one_never_does()
        {
            //The Extras' chapters are in the set and have scenes of their own (#1387): a level the player has started there is a
            //level they have seen, whatever part of the set it is in. Extras levels are always open, and open is not played
            int heart = First("The Gallery");
            Assert.True(SET.IsExtra(heart));

            PlayerProgress progress = MeadowCleared();
            Assert.True(new CampaignRules(SET, progress).IsLevelUnlocked(heart));
            Assert.DoesNotContain(heart, Pool(progress, SceneOf("The Gallery")));
            Assert.False(new CampaignRules(SET, progress).IsLevelPreviewable(heart));

            progress.RecordStart(SET.Levels[heart].File);
            Assert.Contains(heart, Pool(progress, SceneOf("The Gallery")));
            Assert.DoesNotContain(heart + 1, Pool(progress, SceneOf("The Gallery")));
            Assert.True(new CampaignRules(SET, progress).ChapterHasPreview(heart));
        }

        [Fact]
        public void A_player_who_tried_an_unfinished_chapter_before_New_Game_has_played_nothing_of_the_game()
        {
            //The Extras' chapters are open from the first launch (#1387). "Played nothing" is the campaign's alone, so the menu
            //still hangs the level New Game opens and the launch can still open on the Meadow: counted over the whole set, one
            //start in the Extras took the Meadow's map away and left the launch only the scene of an unfinished chapter
            int heart = First("The Gallery");
            var progress = new PlayerProgress();
            progress.RecordStart(SET.Levels[heart].File);

            var rules = new CampaignRules(SET, progress);
            Assert.False(rules.HasPlayed);
            Assert.Equal([CampaignRules.NEW_GAME_LEVEL], Pool(progress, SceneOf("The Meadow")));
            Assert.True(rules.ChapterHasPreview(First("The Meadow")));

            //The level tried still hangs over its own scene, when that scene is the one on screen
            Assert.Equal([heart], Pool(progress, SceneOf("The Gallery")));

            //And a clear there is no more "played" than a start
            progress.Record(SET.Levels[heart].File, score: 1000, stars: 3);
            Assert.False(new CampaignRules(SET, progress).HasPlayed);
            Assert.Equal([CampaignRules.NEW_GAME_LEVEL], Pool(progress, SceneOf("The Meadow")));

            //A start in the campaign is what turns it, and the level New Game opens then hangs only if it was the one played
            progress.RecordStart(SET.Levels[CampaignRules.NEW_GAME_LEVEL + 1].File);
            Assert.True(new CampaignRules(SET, progress).HasPlayed);
            Assert.Equal([CampaignRules.NEW_GAME_LEVEL + 1], Pool(progress, SceneOf("The Meadow")));
        }

        [Fact]
        public void A_scene_whose_chapter_has_nothing_played_and_a_scene_no_chapter_uses_hang_no_map()
        {
            PlayerProgress progress = MeadowCleared();
            progress.RecordStart(SET.Levels[First("The Coil")].File);

            Assert.Empty(Pool(progress, SceneOf("The Arcade")));

            //The sea is a scene no chapter is played in
            Assert.DoesNotContain(CHAPTERS, c => c.Scene == SceneKind.Sea);
            Assert.Empty(Pool(progress, SceneKind.Sea));

            //And the launch draws only the two chapters played
            var rules = new CampaignRules(SET, progress);
            Assert.Equal([First("The Meadow"), First("The Coil")],
                CHAPTERS.Where(c => rules.ChapterHasPreview(c.First)).Select(c => c.First));
        }

        [Fact]
        public void A_skip_counts_as_played_and_the_debug_unlock_opens_every_level_of_the_scene()
        {
            PlayerProgress progress = MeadowCleared();
            progress.Skip(SET.Levels[First("The Coil")].File);
            Assert.Equal([First("The Coil")], Pool(progress, SceneOf("The Coil")));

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
