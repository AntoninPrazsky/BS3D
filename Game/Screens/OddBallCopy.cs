using Prazsky.BS3D;
using Prazsky.BS3D.GameStructure;

namespace BS3D.Screens
{
    /// <summary>
    /// What Help's ODD BALLS tab says about each kind of ball that is not ordinary (#633), <b>keyed by the kind</b>, kept
    /// apart from the page so the list is one place and a test can ask whether every <see cref="BallKind"/> has an entry
    /// (<c>OddBallCopyTests</c>) — #584's deferred per-kind check, whose Help half this is. The page draws
    /// <see cref="Entries"/> and nothing else, each with the kind's own ball beside it (#856, <c>HelpPage</c>);
    /// <see cref="Waiting"/> keeps the entries of the kinds no campaign level places (#1390).
    /// <para>
    /// <b>Two groups, told apart by the kind and not by a flag.</b> The ones the campaign places in the cluster come first,
    /// in the order a player meets them (glass at level 32, the Silhouettes' Umbrella, since #736, and buckshot at 53). The
    /// two the cannon holds, the rainbow ball (the wildcard) and the Cutter (the Cut's round, #895), come last under a line of
    /// their own (<see cref="GunLead"/>): they arrive in the gun rather than in the cluster, which is what
    /// <see cref="BallKinds.Shootable"/> says (<see cref="Entry.InGun"/>), so a shot-only kind added later joins the second
    /// group by itself and fails the test until it has its entry. <see cref="BallKind.Normal"/> needs none.
    /// </para>
    /// <para>
    /// <b>An entry is the kind's name and what it does, never what it looks like</b> (#999): the live ball stands beside it
    /// (#856), so a clause describing the finish told the player nothing the square does not, and was wrong on the one
    /// page that explains it each time a look was redrawn (#622). The name is the entry's heading, on a line of its own in the
    /// display face (<c>HelpPage.Headed</c>), so a player who comes here for the strange ball that just turned up finds it
    /// by its name down the column and reads one sentence.
    /// </para>
    /// <para>
    /// The colour is what the live ball beside the entry is drawn in (#856): any for the kinds that have none of their own
    /// (the glass takes the first colour to land on it, the pellets, the bomb, the zap and the stone are drawn colourless),
    /// and a different one down the column for the kinds that keep theirs, so the column reads as a set rather than a row of
    /// red balls. The rainbow ball and the Cutter ignore it: the first shows whatever the page's own cycle is crossing
    /// between (<c>HelpPage</c> steps one), the second is steel.
    /// </para>
    /// </summary>
    internal static class OddBallCopy
    {
        /// <summary>One kind's line: the kind, the colour its ball is drawn in beside it, its name and what the page says it does.</summary>
        internal readonly record struct Entry(BallKind Kind, BallType Colour, string Name, string Text)
        {
            /// <summary>
            /// Whether the cannon holds this kind rather than the cluster (<see cref="BallKinds.Shootable"/>): drawn in
            /// its loaded pose, the way the round in the bore is — it does not breathe, and a Cutter's blade idles.
            /// </summary>
            internal bool InGun => BallKinds.Shootable(Kind);
        }

        /// <summary>The line that stands before the kinds the cannon holds, in the manner of the paragraph that said it before they had a square each.</summary>
        internal const string GunLead = "And two that arrive in your cannon rather than in the cluster.";

        //DEAD WEIGHT (#1023), after the cannon's two under a line of its own: not a kind, so not an entry of the table, but the odd
        //ball a player is likeliest to meet - any colour that has come to rest above the field's floor after the cluster let it
        //go, drawn with pixels missing (#620). A friend of the owner's took it for a special he could not make sense of, which
        //is why it stands on this tab: it is where a player looks for a strange ball. Its square draws the mark as the map
        //does, and the tutorial's card (Tutorial, "deadweight") says the same in fewer words. Its last sentence is the
        //timeout (#1191, LooseBallTimeout): the ball dissolves the rest of the way and is gone.

        /// <summary>The line before the dead weight's entry.</summary>
        internal const string DeadLead = "And one that is no special at all, just a ball on its way out.";

        /// <summary>The dead weight's heading.</summary>
        internal const string DeadName = "Shot down";

        /// <summary>What the dead weight's entry says.</summary>
        internal const string DeadText = "It has been shot down and counted, but got stuck on its way down. Your shots pass "
            + "straight through it, so there is no need to aim at it. It fades away after a few seconds.";

        /// <summary>The colour the dead weight's ball is drawn in beside it.</summary>
        internal const BallType DeadColour = BallType.Type2;

        /// <summary>What the page shows: the kinds a campaign level places in its cluster, then the cannon's.</summary>
        internal static readonly Entry[] Entries =
        {
            new(BallKind.Transparent, BallType.Type3, "Glass", "The first ball that lands against it colours it, and from then on it "
                + "is an ordinary ball of that colour: a cell whose colour you choose."),
            new(BallKind.Buckshot, BallType.Type4, "Buckshot", "No colour takes it, and the level is not cleared while it hangs. Cut "
                + "away whatever holds it up and it pours out."),

            //The cannon's two (#895). The rainbow ball's sentences are the paragraph that stood here before it had a square,
            //and its last names where a level deals one: the Grid's three, an Extras chapter since #1387, so no campaign
            //level (#1390). The Cutter's are the Cut's whole story, which the Controls tab leaves here (#997)
            new(BallKind.Wildcard, BallType.Type1, "Rainbow ball", "It never settles on a colour while it is loaded, and becomes "
                + "whatever completes a group where it lands: the landing preview already wears that colour. The Prism turns your "
                + "next ball into one, and a few levels of the unfinished chapters hand them out."),
            new(BallKind.Cutter, BallType.Type1, "Cutter", "What the Cut turns your next ball into. It destroys the whole storey it "
                + "hits, so what hung on it falls; what it would cut off lights up as you aim, never more than the lower half."),
        };

        /// <summary>
        /// The cluster's kinds <b>no campaign level places</b>, their entries ready and not on the page: Help is the campaign's,
        /// so it does not explain a ball its player cannot meet (the owner's ruling of 2026-12-23, #1390). In the Extras'
        /// unfinished chapters the kind's own card names it on the first meeting (<see cref="Tutorial"/>). <b>A kind moves to
        /// <see cref="Entries"/> in the change that puts it in a campaign level</b>, and back when the last one goes:
        /// <c>HelpFiguresTests</c> reads the shipped levels and fails until it does.
        /// </summary>
        internal static readonly Entry[] Waiting =
        {
            new(BallKind.Bomb, BallType.Type8, "Bomb", "Land a shot beside it, or bring it down, and it blows up everything around "
                + "it, whatever the colour."),
            new(BallKind.Zap, BallType.Type5, "Zap", "Land a shot beside it and every ordinary ball of your shot’s colour comes "
                + "off the field, wherever it hangs, and the zap with them."),
            //Not "only to losing whatever holds it up" (#1390): a bomb's blast, acid and the Cut take stone like any ball.
            //And the level is done without it (BallKinds.Removable), which is where Help's goal leaves it
            new(BallKind.Rock, BallType.Type4, "Stone", "It cannot be matched and never falls to a colour: it falls when whatever "
                + "holds it up goes, and the level is done without it. A wall of stone is a wall you have to go around."),
            new(BallKind.Acid, BallType.Type2, "Acid", "Land a shot beside it and it eats straight down through the cluster beneath "
                + "it until it reaches a gap. Whatever it was holding up comes down with it."),
            new(BallKind.Frozen, BallType.Type1, "Frozen", "Nothing matches it and no shot removes it until you clear a group next "
                + "to it. Then the ice breaks, and it is an ordinary ball of the colour you could see all along."),
            new(BallKind.Infectious, BallType.Type7, "Infectious", "It matches like any ball of its colour, but every shot you fire "
                + "it makes one healthy neighbour sick, the highest one, and hardens into stone itself. Match it away early: the "
                + "stone it leaves is permanent."),
            new(BallKind.Gravity, BallType.Type6, "Gravity", "An ordinary ball that pulls on shots passing near it and bends their "
                + "flight. The aim preview shows the bend."),
            new(BallKind.Heavy, BallType.Type3, "Heavy", "An ordinary ball many times heavier than the rest. Whatever hangs from it "
                + "sits lower in the cluster, nearer the line."),
        };
    }
}
