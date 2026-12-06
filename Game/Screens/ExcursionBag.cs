using System;

namespace BS3D.Screens
{
    /// <summary>Where one excursion of the menu's flight goes: in among the cluster (#599), round the gun (#1040) or over the glass (#1214).</summary>
    internal enum Excursion { Cluster, Gun, Glass }

    /// <summary>
    /// Which way each cycle of the menu's flight goes (#1324): dealt in rounds of three, one of each kind, so the glass is never
    /// left to luck. The owner left the menu running at Ultra and never saw the pass over the glass; it was one independent
    /// draw in four, so a sitting went two minutes without it about one time in two and five minutes about one time in six.
    /// <para>
    /// <b>The bounds</b>: each kind is a third of the excursions; no kind flies twice running; at most
    /// <see cref="MAX_GLASS_GAP"/> other excursions stand between two passes over the glass; and a fresh front end
    /// (<see cref="LeadWithGlass"/>) flies the glass first, so whoever opens the menu sees it after the establishing shot.
    /// At a gap of two the glass is every third excursion and the dice choose only the order of the gun and the cluster
    /// between; a gap of three would let the glass wander inside its round, at about a minute more of the longest wait.
    /// Pure and seeded from outside, so <c>ExcursionBagTests</c> deals it.
    /// </para>
    /// </summary>
    internal sealed class ExcursionBag
    {
        /// <summary>One of each kind a round.</summary>
        public const int ROUND = 3;

        /// <summary>
        /// The most excursions of the other kinds between two passes over the glass: about two minutes and a quarter at the legs'
        /// longest rolls (<c>ExcursionBagTests</c>), where the independent draw left it to luck.
        /// </summary>
        public const int MAX_GLASS_GAP = 2;

        private readonly Excursion[] _round = new Excursion[ROUND];
        private int _next = ROUND;
        private Excursion _last = Excursion.Cluster;

        //How many of the last round's excursions came after its glass: the run of other kinds the next round continues
        private int _sinceGlass;

        private bool _glassLeads = true;

        /// <summary>The next draw is the glass and starts a fresh round: a front end that has just been opened.</summary>
        public void LeadWithGlass()
        {
            _glassLeads = true;
            _next = ROUND;
        }

        /// <summary>The next excursion.</summary>
        public Excursion Draw(Random random)
        {
            if (_next >= ROUND) Refill(random);

            _last = _round[_next++];
            _sinceGlass = _last == Excursion.Glass ? 0 : _sinceGlass + 1;
            return _last;
        }

        private void Refill(Random random)
        {
            //Where the glass may stand in this round: no later than the gap allows after the last one, never first straight
            //after a glass (no kind twice running), first on a fresh front end
            int latest = Math.Min(ROUND - 1, MAX_GLASS_GAP - _sinceGlass);
            int earliest = _sinceGlass == 0 ? 1 : 0;
            int glass = _glassLeads ? 0 : earliest + random.Next(latest - earliest + 1);
            _glassLeads = false;

            //The other two in the other two places, in either order, the one in front not the kind that flew last
            bool gunFirst = random.Next(2) == 0;
            int slot = 0;
            for (int i = 0; i < ROUND; i++)
            {
                if (i == glass)
                {
                    _round[i] = Excursion.Glass;
                    continue;
                }

                _round[i] = (slot++ == 0) == gunFirst ? Excursion.Gun : Excursion.Cluster;
            }

            if (_round[0] == _last && _round[0] != Excursion.Glass)
            {
                int other = Array.IndexOf(_round, _last == Excursion.Gun ? Excursion.Cluster : Excursion.Gun);
                (_round[0], _round[other]) = (_round[other], _round[0]);
            }

            _next = 0;
        }
    }
}
