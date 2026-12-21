using Prazsky.Core.Render;
using System;
using System.Collections.Generic;

namespace Prazsky.BS3D.Levels
{
    /// <summary>
    /// What a campaign has open, finished and left to skip: a <see cref="LevelSet"/>'s gates read against a
    /// <see cref="PlayerProgress"/>. The Game asks every one of these questions through <c>BS3DGame</c>'s members of the same
    /// names; they stood there, in the window's class, until #1251 found that no test could reach them
    /// (<c>CampaignRulesTests</c> does now).
    /// <para>
    /// <b>It is also where the campaign ends and the Extras begin</b> (#1387, the owner's ruling of 2026-12-19). A set may
    /// name blocks that are outside the campaign (<see cref="LevelSet.Extras"/>: the unfinished chapters the game lists
    /// under Extras), and every answer here is the campaign's: its stars, its frontier, its chapters and its end. An Extras
    /// entry is always open, earns stars that are shown on it and counted nowhere, finishes no chapter and no campaign,
    /// has no skip, and holds only the tools the player has reached in the campaign.
    /// </para>
    /// </summary>
    /// <param name="set">The campaign, or null: the built-in level plays, and nothing is gated.</param>
    /// <param name="progress">The player's save, or null for none.</param>
    /// <param name="unlockAll">The debug unlock (#349): everything is open, and the save is untouched.</param>
    public readonly struct CampaignRules(LevelSet set, PlayerProgress progress, bool unlockAll = false)
    {
        /// <summary>
        /// All the stars collected across the campaign — the currency unlocks are weighed in. <b>Every star the save
        /// holds except those earned on an Extras level</b> (#1387: a star earned there opens nothing in the campaign), so
        /// a level retired from the set keeps its stars the player's, as it always did (#649).
        /// <para>
        /// ⚠ <b>The total can fall between two builds</b>, which it never could: a save from before the Extras holds stars
        /// on the chapters that moved there, and they stop counting. <see cref="IsLevelUnlocked"/> answers for it.
        /// </para>
        /// </summary>
        public int TotalStars
        {
            get
            {
                if (progress == null) return 0;

                int total = progress.TotalStars;

                if (set != null)
                    for (int i = set.CampaignCount; i < set.Count; i++)
                        total -= progress.StarsFor(set.Levels[i].File);

                return total;
            }
        }

        /// <summary>
        /// Whether the entry is one of the <b>campaign's</b> (#1387): not an Extras level, and not an index outside the
        /// set. What a clear must be to count: towards the boards, the play counts and everything else that leaves the
        /// machine, and towards a chapter's and the campaign's end.
        /// </summary>
        public bool InCampaign(int index) => set != null && index >= 0 && index < set.CampaignCount;

        /// <summary>The best stars one entry has earned, or 0 for a level never cleared.</summary>
        public int LevelStars(int index) =>
            progress != null && set != null && index >= 0 && index < set.Count
                ? progress.StarsFor(set.Levels[index].File)
                : 0;

        /// <summary>
        /// The total stars the entry demands before it unlocks. Zero — an absent rule, a missing set and an
        /// index outside it — means open from the start, which is the read site the nullable rule is
        /// documented against, like the budget's and the ceiling's in <c>GameplayScreen.Rules.cs</c>.
        /// </summary>
        public int LevelMinStars(int index) =>
            set != null && index >= 0 && index < set.Count
                ? set.Levels[index].MinStars.GetValueOrDefault()
                : 0;

        /// <summary>Whether the player skipped past this entry rather than clearing it (#347).</summary>
        public bool LevelSkipped(int index) =>
            progress != null && set != null && index >= 0 && index < set.Count
            && progress.WasSkipped(set.Levels[index].File);

        /// <summary>
        /// Whether the player is <b>done with</b> this entry, one way or the other: cleared, or skipped past.
        /// The frontier walks on this rather than on the clear alone, which is the whole of what a skip buys.
        /// </summary>
        public bool LevelFinished(int index) => LevelStars(index) > 0 || LevelSkipped(index);

        /// <summary>
        /// <b>The campaign's frontier: the first entry the player has neither cleared nor skipped</b>, and —
        /// by the sequence rule in <see cref="IsLevelUnlocked"/> — the only unfinished level they may play.
        /// The campaign's count (<see cref="LevelSet.CampaignCount"/>) once every level is behind them, which is what makes
        /// that rule open the whole campaign to a player who has finished it rather than closing it behind them. The
        /// Extras are no part of the walk: they have no frontier.
        /// <para>
        /// A level counts as cleared when it holds at least one star, which is <see cref="IsBlockComplete"/>'s
        /// test and the picker's tiles', and it is sound because <c>StarRating.Rate</c> has a floor of one:
        /// "the one star that cleared always is". A clear that rated zero would leave the player standing on a
        /// level they had just finished.
        /// </para>
        /// <para>
        /// Walked rather than cached, deliberately. It is a dictionary lookup per entry up to the frontier, off a page
        /// refresh and a level's end, never off a frame; the costly caller is <c>LevelSelectPage.FrontierChapter</c>, which
        /// asks it once per level when the picker opens. A cache would buy that back for three
        /// invalidation points (the record, the reset, the load) that must never be missed, and a stale
        /// frontier is a campaign that will not open its next level.
        /// </para>
        /// </summary>
        public int FirstUnfinishedLevel
        {
            get
            {
                if (set == null) return int.MaxValue;

                int campaign = set.CampaignCount;

                for (int i = 0; i < campaign; i++)
                    if (!LevelFinished(i)) return i;

                return campaign;
            }
        }

        /// <summary>
        /// Whether the entry is past the frontier — locked because the player has not got there yet, rather
        /// than because they are short of stars. The two locks are different sentences on the picker's tiles
        /// and in its detail line, and a tile that quoted a star price the player already holds would read as
        /// a bug rather than as a rule.
        /// </summary>
        public bool IsLevelBeyondReach(int index) =>
            !unlockAll && !IsExtra(index) && index > FirstUnfinishedLevel && !LevelFinished(index);

        private bool IsExtra(int index) => set != null && set.IsExtra(index);

        /// <summary>
        /// Whether the entry may be played yet: <b>enough stars, and no further than one level past what the
        /// player has cleared</b>. A missing set (the built-in level) and an unauthored gate are both open, so
        /// the gate only ever bites where a set said it should.
        /// <para>
        /// <b>The one place the debug unlock is answered</b> (#349), which is why it is answered here and not
        /// at the six call sites: the level select's tiles and its chapter reach, the result page's "next
        /// level", and the front end's choice of backdrop level all go through this, so a short-circuit here
        /// cannot leave one of them disagreeing with the others about what is open.
        /// </para>
        /// <para>
        /// <b>⚠ The sequence half is #347's fix and it is a fix at the ROOT rather than at the symptom</b>
        /// (the owner's ruling: only ever one level ahead opens). The star gate alone is a *total*, so a
        /// player banking four stars a level ran ahead of themselves — levels 40 and 41 open while 37 was
        /// never played — and the campaign could be finished with holes in it. That is what let
        /// CAMPAIGN COMPLETE fire on a campaign that was not complete; every other cure for that fires the
        /// banner correctly at the end of a run the player should never have been able to make. The star gate
        /// is kept underneath rather than replaced: it is the thing that says a struggling player must go back
        /// and rate a level better before the next one opens, and it is the economy the set's own
        /// <c>MinStars</c> values are authored against.
        /// </para>
        /// <para>
        /// <b>⚠ A LEVEL ALREADY CLEARED IS ALWAYS OPEN, whatever the sequence says, and that clause is not
        /// theoretical.</b> The rule arrived on a campaign that had been played under the old one, and the
        /// author's own save holds <b>65 cleared levels with its frontier at 38 — 28 of them sit past it</b>.
        /// Without this clause the new rule would have shut twenty-eight levels the player had beaten,
        /// which does not read as a rule tightening; it reads as lost progress. A save from the debug unlock
        /// (#349) reaches the same state by the same road.
        /// </para>
        /// <para>
        /// <b>⚠ And whatever the star gate says, since #1387.</b> Until then a finished level's price was always met,
        /// because the total only ever rose, so the price was asked of every entry and it cost a finished one nothing.
        /// With the Extras the total can fall (<see cref="TotalStars"/>): a save that paid its way with stars from a
        /// chapter that moved there would have found levels it had cleared shut behind a price. A level the player is
        /// done with is open; the price is asked of the frontier.
        /// </para>
        /// <para>
        /// <b>An Extras level is always open</b> (#1387): those chapters are not a progression.
        /// </para>
        /// </summary>
        public bool IsLevelUnlocked(int index) =>
            unlockAll
            || IsExtra(index)
            || LevelFinished(index)
            || (TotalStars >= LevelMinStars(index) && index <= FirstUnfinishedLevel);

        /// <summary>
        /// Whether <b>every</b> level of the block containing <paramref name="index"/> has been cleared — which
        /// is what finishing a block means, and it is deliberately not "the last level of the block was cleared".
        /// <para>
        /// A skip (#347), the debug unlock and a save from before the sequence rule all leave a hole behind the player, and a
        /// block with a hole is not finished. Asking whether the whole run is cleared is right however they got there, and it
        /// makes the milestone survive the return: the clear of the level that was left is the one that completes the block,
        /// which is exactly when it should fire.
        /// </para>
        /// <para>
        /// A level counts as cleared when it holds at least one star, which is the same test the picker's tiles
        /// read. A set with no blocks has every entry in a run of one, so this is simply "was this level
        /// cleared" there, and <see cref="Prazsky.BS3D.Levels.LevelSet.HasBlocks"/> is what keeps a milestone
        /// from being claimed for it.
        /// </para>
        /// </summary>
        public bool IsBlockComplete(int index)
        {
            if (set == null || progress == null || index < 0 || index >= set.Count) return false;

            set.BlockRange(index, out int first, out int last);

            for (int i = first; i <= last; i++)
                if (progress.StarsFor(set.Levels[i].File) <= 0) return false;

            return true;
        }

        /// <summary>
        /// Whether clearing <paramref name="index"/> <b>right now</b> would finish its block — every other level
        /// of the chapter already cleared, and the chapter not already finished. It is the question the game
        /// actually has at the moment a field empties, which is <i>before</i> the clear has been recorded, so
        /// <see cref="IsBlockComplete"/> would answer it one level short.
        /// <para>
        /// The "not already finished" half is what makes a <b>replay</b> an ordinary clear. Take a block whose
        /// ten levels are all cleared and play the third again: every other level is cleared, so the first test
        /// passes on its own and the milestone would fire every time the player went back for a better rating.
        /// </para>
        /// <para>
        /// <b>Never for an Extras level</b> (#1387): a chapter that is not part of the game has no milestone, and "block 2
        /// of 7 complete" there would read as the campaign's.
        /// </para>
        /// </summary>
        public bool WouldCompleteBlock(int index)
        {
            if (set == null || progress == null || index < 0 || index >= set.Count) return false;
            if (!set.HasBlocks || set.IsExtra(index) || IsBlockComplete(index)) return false;

            set.BlockRange(index, out int first, out int last);

            for (int i = first; i <= last; i++)
                if (i != index && progress.StarsFor(set.Levels[i].File) <= 0) return false;

            return true;
        }

        /// <summary>
        /// Whether clearing <paramref name="index"/> <b>right now</b> would finish the campaign — every other
        /// level already cleared, and the campaign not already finished. <see cref="WouldCompleteBlock"/>'s
        /// question one scale up, asked at the same moment and for the same reason: the field empties before
        /// the clear is recorded, so "is every level finished" would answer it one level short. A set of one entry has no
        /// campaign to finish (#215). <b>The campaign's levels alone</b> (#1387): it ends on its own last level with the
        /// Extras untouched, and a clear of an Extras level finishes nothing.
        /// <para>
        /// <b>⚠ This replaces "the level just cleared was the last entry of the set" (#347).</b> That test was
        /// cheap and knowable early, and it was answering a different question: with unlocks gated on a star
        /// <i>total</i>, a player could reach the last entry with earlier levels never played, and clearing it
        /// announced a campaign complete that was full of holes. #347's other half closed the road in
        /// (<see cref="IsLevelUnlocked"/>'s sequence rule), and this closes the claim — <b>both</b>, because
        /// the road can still be opened by the debug unlock (#349) or by a save from an older build, and the
        /// banner must be true whatever let the player stand there.
        /// </para>
        /// <para>
        /// The "not already finished" half makes a <b>replay</b> of the finale an ordinary clear, exactly as
        /// it does for a block: without it, every return visit to the last level would rain confetti again. It is
        /// stated as <b>this level was not finished before this clear</b> rather than as "the campaign is not
        /// complete", which is the same thing on a campaign with no skips in it and the right thing on one
        /// with them — see below.
        /// </para>
        /// <para>
        /// <b>⚠ A SKIP COUNTS AS FINISHED HERE, AND THE MOMENT STILL BELONGS TO A CLEAR.</b> #347's skip lets
        /// the frontier past a level the player cannot beat, and the campaign is complete when every level is
        /// cleared <i>or</i> skipped — the issue's own wording. But this predicate is only ever asked from
        /// <c>CheckLevelCleared</c>, so the celebration always lands on a level the player actually finished,
        /// never on the skip itself. That leaves one gap and it is deliberate: a player whose <i>last</i>
        /// unfinished level is one they skip ends the campaign without the moment, and going back to clear
        /// some earlier skipped level does not summon it afterwards (that level was already finished before
        /// the clear). Ending a campaign by skipping its last wall is not the ending the confetti is for.
        /// </para>
        /// </summary>
        public bool WouldCompleteCampaign(int index)
        {
            if (set == null || progress == null || index < 0) return false;

            int campaign = set.CampaignCount;

            if (index >= campaign || campaign <= 1 || LevelFinished(index)) return false;

            for (int i = 0; i < campaign; i++)
                if (i != index && !LevelFinished(i)) return false;

            return true;
        }

        /// <summary>
        /// How many skips a chapter may hold — <b>one</b>, the owner's bound, and the reason the skip is a
        /// relief valve rather than a road through the campaign. It is per <i>chapter</i> and not per
        /// campaign because the sequence rule (<see cref="IsLevelUnlocked"/>) turned a level the player cannot
        /// beat into a wall across the whole set: one skip in the whole of it leaves them permanently stuck on the
        /// second such wall. A chapter is ten levels, so a skip can never take the player past one.
        /// </summary>
        public const int SKIPS_PER_BLOCK = 1;

        /// <summary>
        /// Whether the player may skip this level right now: it is not one they have already finished, there
        /// is somewhere to skip <i>to</i>, and their chapter's budget is unspent.
        /// <para>
        /// <b>The budget is per chapter where the set has chapters and per campaign where it does not.</b> A
        /// set with no blocks puts every entry in a run of one (see <see cref="IsBlockComplete"/>), so a
        /// per-block budget there would be one skip per level, which is no budget at all.
        /// </para>
        /// <para>
        /// It deliberately does <b>not</b> ask whether the player has failed the level, or how often. The
        /// bound is the budget, not a toll: a player who knows a level is not for them should not have to lose
        /// to it three times to be allowed to say so, and a counter of failures per level is state nobody
        /// wants to persist.
        /// </para>
        /// </summary>
        public bool CanSkipLevel(int index)
        {
            if (set == null || progress == null || index < 0 || index >= set.Count) return false;

            //Nothing to relieve: the level is behind them, or it is the campaign's last one and a skip would lead
            //nowhere, or it is an Extras level (#1387), which stands in no one's way: every one of them is open.
            if (LevelFinished(index) || set.IsExtra(index) || !set.HasNextInPart(index)) return false;

            //⚠ AND THE SKIP MAY NOT SMUGGLE THE PLAYER PAST THE STAR GATE. It moves the frontier, which is
            //the sequence half of IsLevelUnlocked and nothing else; the price half still stands. Without this
            //the button would drop the player into a level the picker calls locked — the two surfaces
            //disagreeing about the same entry, which is the fault #349's one-place answer exists to prevent.
            //A player who is both stuck and short of stars is being told something real by the absence: the
            //way on is a better rating somewhere behind them, and the next level's own tile says the price.
            if (TotalStars < LevelMinStars(index + 1)) return false;

            return SkipsLeftIn(index) > 0;
        }

        /// <summary>
        /// How many skips are left in the chapter holding <paramref name="index"/> — what the button says out
        /// loud, so the player is told what they are spending rather than finding out afterwards.
        /// </summary>
        public int SkipsLeftIn(int index)
        {
            if (set == null || progress == null || index < 0 || index >= set.Count) return 0;

            int first = 0, last = set.Count - 1;

            if (set.HasBlocks) set.BlockRange(index, out first, out last);

            int spent = 0;

            for (int i = first; i <= last; i++)
                if (LevelSkipped(i)) spent++;

            return Math.Max(0, SKIPS_PER_BLOCK - spent);
        }

        /// <summary>
        /// Whether the save holds any progress at all — a level cleared or skipped (#607). What turns the main
        /// menu's first entry from New Game into Continue when no session stands. False off a set, where the
        /// built-in level has no campaign to be part way through, and for a save that has only played Extras levels
        /// (#1387): those are no part of what Continue picks up.
        /// </summary>
        public bool HasProgress
        {
            get
            {
                if (set == null) return false;

                int campaign = set.CampaignCount;

                for (int i = 0; i < campaign; i++)
                    if (LevelFinished(i)) return true;

                return false;
            }
        }

        /// <summary>Whether the player has ever started this entry (#1371): see <see cref="PlayerProgress.Started"/>.</summary>
        public bool LevelStarted(int index) =>
            progress != null && set != null && index >= 0 && index < set.Count
            && progress.WasStarted(set.Levels[index].File);

        /// <summary>
        /// The entry New Game opens on a save with nothing in it (<c>BS3DGame.NewGameOrContinue</c>): the first. What a fresh
        /// profile's menu hangs (#1371).
        /// </summary>
        public const int NEW_GAME_LEVEL = 0;

        /// <summary>
        /// Whether the save has <b>played</b> anything of the campaign: a level cleared, skipped or only started (#1371). Not
        /// <see cref="HasProgress"/>, which a start does not turn: a level lost is not progress, but it is a level the player has
        /// seen. <b>The campaign's levels alone</b> (#1387): the Extras' chapters are open from the first launch, and a player
        /// who tried one before New Game has still played nothing of the game, so the menu still hangs the level New Game
        /// opens (<see cref="NEW_GAME_LEVEL"/>) and the launch still opens on its scene.
        /// </summary>
        public bool HasPlayed
        {
            get
            {
                if (set == null) return false;

                for (int i = 0, campaign = set.CampaignCount; i < campaign; i++)
                    if (LevelFinished(i) || LevelStarted(i)) return true;

                return false;
            }
        }

        /// <summary>
        /// Whether the front end's preview may hang this entry (#1371, the owner's ruling of 2026-12-13): a level the player has
        /// <b>cleared, skipped or at least started</b>, so the menu shows only what the player has seen. On a save that has played
        /// nothing of the campaign, the level New Game opens too (<see cref="NEW_GAME_LEVEL"/>), so a first launch still hangs a map. The
        /// debug unlock (#349) opens every entry here as it does on the picker. It replaced "any unlocked entry, played or not"
        /// (#266), under which the menu hung the next level, never seen.
        /// </summary>
        public bool IsLevelPreviewable(int index) => PreviewableGiven(index, HasPlayed);

        private bool PreviewableGiven(int index, bool played) =>
            set != null && index >= 0 && index < set.Count
            && (unlockAll || LevelFinished(index) || LevelStarted(index) || (!played && index == NEW_GAME_LEVEL));

        /// <summary>
        /// The entries the front end's random roll may hang over <paramref name="scene"/> (#1371): the previewable ones
        /// (<see cref="IsLevelPreviewable"/>) of every chapter played in that scene, so the map on screen is the scene's own and
        /// one the player has seen. A scene no chapter uses, or whose chapters hold nothing played, gives none: the front end then
        /// stands bare, the island and the glass, rather than hang another chapter's map in it. A set that names no chapter at
        /// all takes its previewable entries whatever the scene, as the launch roll then draws every scene.
        /// </summary>
        /// <param name="chapterScenes">The set's chapters and their scenes, <see cref="LevelSet.ChapterScenes"/>.</param>
        /// <param name="scene">The scene on screen.</param>
        /// <param name="pool">Cleared, then filled in set order.</param>
        public void MenuPreviewPool(IReadOnlyList<(int First, SceneKind Scene)> chapterScenes, SceneKind scene, List<int> pool)
        {
            pool.Clear();
            if (set == null) return;

            bool played = HasPlayed;

            if (chapterScenes.Count == 0)
            {
                for (int i = 0; i < set.Count; i++)
                    if (PreviewableGiven(i, played)) pool.Add(i);

                return;
            }

            foreach ((int first, SceneKind chapterScene) in chapterScenes)
            {
                if (chapterScene != scene) continue;

                set.BlockRange(first, out int start, out int last);
                for (int i = start; i <= last; i++)
                    if (PreviewableGiven(i, played)) pool.Add(i);
            }
        }

        /// <summary>
        /// Whether the chapter that opens at <paramref name="first"/> holds an entry the front end may hang
        /// (<see cref="IsLevelPreviewable"/>): what the launch scene is drawn from (#1371), so a launch does not open on a scene
        /// whose map would stand bare.
        /// </summary>
        public bool ChapterHasPreview(int first)
        {
            if (set == null || first < 0 || first >= set.Count) return false;

            bool played = HasPlayed;
            set.BlockRange(first, out int start, out int last);

            for (int i = start; i <= last; i++)
                if (PreviewableGiven(i, played)) return true;

            return false;
        }

        /// <summary>
        /// Where Continue picks the campaign up when no session stands (#607): the first entry the player has
        /// neither cleared nor skipped <b>and may play</b>, in set order — which by the sequence rule in
        /// <see cref="IsLevelUnlocked"/> is the frontier itself when its star gate is met, and nothing (−1)
        /// when it is not, or when every level is finished. Walked on a press, never on a frame. A campaign level always
        /// (#1387): a save that stood in a chapter since moved to the Extras continues on the campaign's own frontier.
        /// </summary>
        public int ContinueLevel
        {
            get
            {
                if (set == null) return -1;

                int campaign = set.CampaignCount;

                for (int i = 0; i < campaign; i++)
                    if (!LevelFinished(i) && IsLevelUnlocked(i)) return i;

                return -1;
            }
        }

        /// <summary>
        /// How many Prism charges a session on the entry starts with (#1273): the set's own rule
        /// (<see cref="LevelSet.PrismChargesAt"/>) for a campaign level, and for an Extras level the same once the player
        /// has <b>reached</b> the tool in the campaign (<see cref="ToolReached"/>), none before.
        /// <para>
        /// The Extras stand behind the whole campaign in the set, so by position they hold every tool, and they are open
        /// from the first launch. Granted by position alone, a newcomer who looked into them would have met the Cut's chip
        /// on a level picked for nothing, ahead of the level that explains it, which is what the owner's ruling of
        /// 2026-12-09 rules out ("no level shows a Cut before the one that explains it", #692).
        /// </para>
        /// </summary>
        public int PrismChargesAt(int index)
        {
            if (set == null) return 0;

            int charges = set.PrismChargesAt(index);
            return charges > 0 && set.IsExtra(index) && !ToolReached(set.PrismFromIndex) ? 0 : charges;
        }

        /// <summary>How many Cut charges a session on the entry starts with (#213, #692): as <see cref="PrismChargesAt"/>, from the Cut's lesson level.</summary>
        public int CutChargesAt(int index)
        {
            if (set == null) return 0;

            int charges = set.CutChargesAt(index);
            return charges > 0 && set.IsExtra(index) && !ToolReached(set.CutLessonIndex) ? 0 : charges;
        }

        /// <summary>
        /// Whether the player has reached the campaign level a tool arrives on (<paramref name="from"/>): started or
        /// finished it, or any campaign level after it. Started is enough, since the tool's card comes up as that level
        /// opens; a save from before starts were recorded (#1371) answers by what it has cleared or skipped. The debug
        /// unlock (#349) has reached everything.
        /// </summary>
        private bool ToolReached(int from)
        {
            if (unlockAll) return true;
            if (from < 0) return false;

            int campaign = set.CampaignCount;

            for (int i = from; i < campaign; i++)
                if (LevelStarted(i) || LevelFinished(i)) return true;

            return false;
        }
    }
}
