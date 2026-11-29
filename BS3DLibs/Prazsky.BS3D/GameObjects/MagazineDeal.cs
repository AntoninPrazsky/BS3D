using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using System;

namespace Prazsky.BS3D
{
    /// <summary>
    /// Which colours the magazine may load: <b>the colours still hanging, and on a field whose gun is held to a band, the
    /// ones hanging inside that band</b> (#1268). One copy for the Game's deal and its transmute and for
    /// <c>Tools/LevelGen</c>'s play probe, which has to load what the game loads to measure it.
    /// <para>
    /// <b>Hanging at all</b> is the older half: a colour that exists nowhere can only be parked, which grows the cluster,
    /// wastes a shot and can make a level unwinnable. <b>Hanging in reach</b> is the same waste on a tall level: its gun
    /// is clamped to a band above the underside and the glass's feed stops the moment the underside is back in reach, so
    /// most of the column's colours hang where no shot can go, and a round of one of them is a round with nowhere to go.
    /// Two outside players said so in their own words (#1005, #1263): on a tall level the gun mostly holds a colour that
    /// is out of reach, and the level is restarted until good balls come.
    /// </para>
    /// <para>
    /// <b>It does not pick the colour that would help most.</b> The draw stays even among the colours it may load, as it
    /// was: choosing the best one would quietly make the game easier, which is a difficulty decision. And <b>a band that
    /// holds no matchable ball restricts nothing</b>: every hanging colour may then be loaded, so the rule can never leave
    /// the gun with nothing to deal (the landing that eats the last of a band, before the feed has brought the next).
    /// </para>
    /// <para>
    /// A colour is in reach when its <b>lowest</b> matchable ball hangs at or under the band's top level, which is all the
    /// census has to keep: one count and one level a colour. What the top level is belongs to the caller, because it is
    /// the session's geometry (the Game: <see cref="AimReachability.HighestReachableLevel"/> under its held clamp).
    /// </para>
    /// </summary>
    public static class MagazineDeal
    {
        /// <summary>The reach of a gun that is held to no band: every level, so every hanging colour may be loaded.</summary>
        public const int WHOLE_FIELD = int.MaxValue;

        /// <summary>
        /// Counts the matchable balls of each colour and notes the lowest level each hangs at. Both spans are indexed by
        /// colour less one and hold <see cref="BallTypes.Count"/> entries; a colour that hangs nowhere is left with a count
        /// of zero and a level no reach contains.
        /// <para>
        /// <b>A ball counts only if its kind lets it be matched</b> (<see cref="BallKinds.Matchable"/>, #323, #325): a rock
        /// wears a colour because every cell does, and counting it would keep that colour in the queue with nothing in the
        /// cluster able to complete it.
        /// </para>
        /// </summary>
        public static void Census(BallsMap map, Span<int> counts, Span<int> lowestLevels)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));

            counts.Clear();
            lowestLevels.Fill(int.MaxValue);

            StaticBall[,,] balls = map.GetStaticBallsArray();
            XZLevel size = XZLevel.FromArray(balls);

            //From the bottom up, so the first ball of a colour is its lowest
            for (int level = 0; level < size.Level; level++)
                for (int x = 0; x < size.X; x++)
                    for (int z = 0; z < size.Z; z++)
                    {
                        StaticBall ball = balls[x, z, level];
                        if (ball == null || !BallKinds.Matchable(ball.Kind)) continue;

                        int index = (int)ball.Type - 1;
                        if (index < 0 || index >= counts.Length) continue;

                        if (counts[index]++ == 0) lowestLevels[index] = level;
                    }
        }

        /// <summary>Whether any colour hangs at or under <paramref name="reachTop"/>: whether the band restricts the deal at all.</summary>
        public static bool AnyInReach(ReadOnlySpan<int> counts, ReadOnlySpan<int> lowestLevels, int reachTop)
        {
            for (int i = 0; i < counts.Length; i++)
                if (counts[i] > 0 && lowestLevels[i] <= reachTop) return true;

            return false;
        }

        /// <summary>
        /// Whether <paramref name="type"/> is a colour the magazine may hold now: it hangs, and it hangs in reach unless
        /// nothing does. What the transmute asks of every loaded round.
        /// </summary>
        public static bool MayLoad(ReadOnlySpan<int> counts, ReadOnlySpan<int> lowestLevels, int reachTop, BallType type)
        {
            int index = (int)type - 1;
            if (index < 0 || index >= counts.Length || counts[index] <= 0) return false;

            return lowestLevels[index] <= reachTop || !AnyInReach(counts, lowestLevels, reachTop);
        }

        /// <summary>
        /// Draws the next colour evenly among the ones <see cref="MayLoad"/> allows, with one call on
        /// <paramref name="random"/>; false, drawing nothing, when no colour hangs at all (an empty field, whose caller
        /// loads whatever keeps the barrel full).
        /// </summary>
        public static bool TryDraw(ReadOnlySpan<int> counts, ReadOnlySpan<int> lowestLevels, int reachTop, Random random,
            out BallType type)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));

            //Asked once rather than through MayLoad per colour, which would walk the census for every one
            int reach = AnyInReach(counts, lowestLevels, reachTop) ? reachTop : WHOLE_FIELD;

            int loadable = 0;
            for (int i = 0; i < counts.Length; i++)
                if (counts[i] > 0 && lowestLevels[i] <= reach) loadable++;

            type = default;
            if (loadable == 0) return false;

            int pick = random.Next(loadable);

            for (int i = 0; i < counts.Length; i++)
            {
                if (counts[i] <= 0 || lowestLevels[i] > reach) continue;
                if (pick == 0) { type = (BallType)(i + 1); return true; }

                pick--;
            }

            return false; //unreachable: pick < loadable, and loadable is the count of the loop's hits
        }
    }
}
