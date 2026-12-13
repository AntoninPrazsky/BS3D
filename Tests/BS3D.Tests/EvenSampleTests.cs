using BS3D.Effects;
using System.Linq;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// Review pass 25 (#400): a walk that finds more balls in the net than its list holds keeps an even sample over them all, not
    /// the first it met (<see cref="EvenSample"/>). What a test can refuse is a sample that keeps one end of the walk, one that
    /// changes from frame to frame over the same walk, and one that leaves out an item while there is room.
    /// </summary>
    public class EvenSampleTests
    {
        private static int[] Walk(int length, int capacity)
        {
            int[] kept = Enumerable.Repeat(-1, capacity).ToArray();
            for (int i = 0; i < length; i++)
            {
                int slot = EvenSample.Slot(i + 1, capacity);
                if (slot >= 0) kept[slot] = i;
            }

            return kept;
        }

        [Fact]
        public void While_there_is_room_every_item_is_kept_in_order()
        {
            Assert.Equal(Enumerable.Range(0, 30), Walk(30, 48).Take(30));
        }

        [Fact]
        public void A_long_walk_is_kept_across_its_whole_length()
        {
            //A thousand items into 48: every tenth of the walk holds a share of the sample, neither end is lost
            int[] kept = Walk(1000, 48);
            Assert.DoesNotContain(-1, kept);
            Assert.Equal(48, kept.Distinct().Count());
            Assert.True(EveryTenthHeld(kept), "the sample leaves a tenth of the walk out, or crowds one");

            //Seen to fire: the list cut at its capacity, as it was, keeps the first tenth alone
            Assert.False(EveryTenthHeld(Enumerable.Range(0, 48).ToArray()));
        }

        //Each tenth of a thousand-item walk holds between one and twelve of the 48 kept
        private static bool EveryTenthHeld(int[] kept) =>
            Enumerable.Range(0, 10).All(tenth => kept.Count(i => i / 100 == tenth) is >= 1 and <= 12);

        /// <summary>
        /// The cluster's walk keeps its crossings this way, and the loss's aim is the middle of all of them, not of the sample.
        /// <c>GameplayScreen</c> needs the graphics device, so its source is what is read, and the rule is run over the walk as
        /// it was.
        /// </summary>
        [Fact]
        public void The_clusters_walk_samples_the_net_evenly_and_aims_at_the_middle_of_them_all()
        {
            string rules = Repository.Code("Game", "Screens", "GameplayScreen.Rules.cs");
            string walk = Repository.Body(rules, "private void WalkCluster(");
            Assert.True(SamplesEvenly(walk), "the walk cuts its crossings at the list's length");
            Assert.Matches(@"_netCrossingSum / _netCrossingsSeen", Repository.Body(rules, "private Vector3 NetCrossingPoint("));

            //Seen to fire: the walk as #1354 wrote it
            Assert.False(SamplesEvenly(@"if (MathF.Abs(at.Y - netY) < reach && _netCrossingCount < _netCrossings.Length)
                            _netCrossings[_netCrossingCount++] = at.ToXna();"));
        }

        private static bool SamplesEvenly(string walk) =>
            System.Text.RegularExpressions.Regex.IsMatch(walk, @"EvenSample\.Slot\(\+\+_netCrossingsSeen, _netCrossings\.Length\)")
            && !walk.Contains("_netCrossingCount < _netCrossings.Length");

        [Fact]
        public void The_same_walk_keeps_the_same_items()
        {
            Assert.Equal(Walk(300, 48), Walk(300, 48));
        }
    }
}
