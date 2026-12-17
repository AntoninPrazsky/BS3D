using System.Collections.Generic;
using Prazsky.BS3D;
using Prazsky.BS3D.GameStructure;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The magazine's per-slot state (#582): a slot's colour, kind and cross-fade are one
    /// <see cref="MagazineSlot"/>, so a shift and a deal move all of it together — the property three
    /// parallel arrays and three callbacks used to keep by hand, and lost once (#392).
    /// </summary>
    public class MagazineTests
    {
        //Deals the colours 1, 2, 3, … in turn, and makes every third ball dealt a wildcard, so each slot's
        //state is recognisable after it has moved
        private sealed class Dealer
        {
            private int _types;
            private int _kinds;

            public BallType NextType() => (BallType)(_types++ % BallTypes.Count + 1);

            public BallKind NextKind() => ++_kinds % 3 == 0 ? BallKind.Wildcard : BallKind.Normal;
        }

        private static Magazine Build() => Build(out _);

        private static Magazine Build(out Dealer dealer)
        {
            dealer = new Dealer();
            return new Magazine(dealer.NextType, dealer.NextKind);
        }

        /// <summary>A fresh queue is dealt whole: colour then kind, in order, and nothing mid-dissolve.</summary>
        [Fact]
        public void FreshQueueIsDealtWholeAndSettled()
        {
            Magazine magazine = Build();

            for (int slot = 0; slot < Magazine.SIZE; slot++)
            {
                MagazineSlot s = magazine.Slot(slot);
                Assert.Equal((BallType)(slot + 1), s.Type);
                Assert.Equal((slot + 1) % 3 == 0 ? BallKind.Wildcard : BallKind.Normal, s.Kind);
                Assert.Equal(s.Type, s.FadingFrom);
                Assert.Equal(0f, s.Transmute);
            }
        }

        /// <summary>
        /// The anchor cut turns a loaded round into a cutter (#213): the kind changes and everything else about the slot stays,
        /// the cutter rides an advance like any round, and firing it deals the tail fresh — a cutter is spent, not
        /// carried along to the next slot.
        /// </summary>
        [Fact]
        public void ACutterReplacesOnlyTheKindAndIsConsumedByAdvance()
        {
            Magazine magazine = Build();
            magazine.Recolour(0, (BallType)9);
            MagazineSlot before = magazine.Slot(0);

            magazine.SetKind(0, BallKind.Cutter);

            MagazineSlot cutter = magazine.Slot(0);
            Assert.Equal(BallKind.Cutter, cutter.Kind);
            Assert.Equal(before.Type, cutter.Type);
            Assert.Equal(before.FadingFrom, cutter.FadingFrom);
            Assert.Equal(before.Transmute, cutter.Transmute);

            //Firing it is an advance: what was behind takes its place and no slot is a cutter any more
            magazine.Advance();
            for (int slot = 0; slot < Magazine.SIZE; slot++) Assert.NotEqual(BallKind.Cutter, magazine.Slot(slot).Kind);
        }

        /// <summary>
        /// The Prism's operation (#1273) is the Cut's: the muzzle round becomes a rainbow ball and keeps its colour, its
        /// place and the dissolve it is part way through, and firing it is an advance.
        /// </summary>
        [Fact]
        public void ARainbowBallReplacesOnlyTheKindAndIsConsumedByAdvance()
        {
            Magazine magazine = Build();
            magazine.Recolour(0, (BallType)9);
            MagazineSlot before = magazine.Slot(0);
            Assert.Equal(BallKind.Normal, before.Kind);

            magazine.SetKind(0, BallKind.Wildcard);

            MagazineSlot rainbow = magazine.Slot(0);
            Assert.Equal(BallKind.Wildcard, rainbow.Kind);
            Assert.Equal(before.Type, rainbow.Type);
            Assert.Equal(before.FadingFrom, rainbow.FadingFrom);
            Assert.Equal(before.Transmute, rainbow.Transmute);

            //The dissolve it was part way through runs on at the re-colour's own pace
            magazine.Step(Magazine.TRANSMUTE_SECONDS * 0.5f);
            Assert.InRange(magazine.Slot(0).Transmute, 0.49f, 0.51f);

            //The round behind it was the muzzle's neighbour and is the muzzle's now
            MagazineSlot behind = magazine.Slot(1);
            magazine.Advance();
            Assert.Equal(behind, magazine.Slot(0));
        }

        /// <summary>A mid-dissolve slot and its kind ride the shift with their colour, and the tail is dealt fresh.</summary>
        [Fact]
        public void AdvanceMovesEachSlotWhole()
        {
            Magazine magazine = Build();
            magazine.Recolour(3, (BallType)9);

            MagazineSlot before = magazine.Slot(3);
            MagazineSlot wildcard = magazine.Slot(2);

            magazine.Advance();

            Assert.Equal(before, magazine.Slot(2));
            Assert.Equal(wildcard, magazine.Slot(1));
            Assert.Equal(BallKind.Wildcard, magazine.Slot(1).Kind);

            MagazineSlot tail = magazine.Slot(Magazine.SIZE - 1);
            Assert.Equal((BallType)(Magazine.SIZE + 1), tail.Type);
            Assert.Equal(0f, tail.Transmute);
        }

        /// <summary>
        /// A re-colour fades out of the colour on screen — for a slot caught mid-fade, the one it was already
        /// fading out of — and the countdown runs linearly to exactly zero.
        /// </summary>
        [Fact]
        public void RecolourFadesOutOfTheVisibleColourAndSettles()
        {
            Magazine magazine = Build();
            BallType original = magazine.Peek(1);

            magazine.Recolour(1, (BallType)7);
            magazine.Step(Magazine.TRANSMUTE_SECONDS / 2f);
            magazine.Recolour(1, (BallType)8);

            MagazineSlot s = magazine.Slot(1);
            Assert.Equal((BallType)8, s.Type);
            Assert.Equal(original, s.FadingFrom);
            Assert.Equal(1f, s.Transmute);
            Assert.Equal(0f, s.TransmuteProgress);

            magazine.Step(Magazine.TRANSMUTE_SECONDS * 2f);
            Assert.Equal(0f, magazine.Slot(1).Transmute);
            Assert.Equal((BallType)8, magazine.Peek(1));
        }

        /// <summary>
        /// A round keeps its <see cref="Magazine.Serial"/> through every shift, and a refill deals serials no round has
        /// had (#1382): the gem rolls which facets light from it, so a round whose number changed while it slid down the
        /// barrel would switch its lit facets at once.
        /// </summary>
        [Fact]
        public void ARoundKeepsItsSerialAndARefillDealsNewOnes()
        {
            Magazine magazine = Build();
            HashSet<int> seen = new();
            for (int slot = 0; slot < Magazine.SIZE; slot++) Assert.True(seen.Add(magazine.Serial(slot)));

            for (int shot = 0; shot < 3 * Magazine.SIZE; shot++)
            {
                int[] before = new int[Magazine.SIZE];
                for (int slot = 0; slot < Magazine.SIZE; slot++) before[slot] = magazine.Serial(slot);

                magazine.Advance();

                for (int slot = 0; slot + 1 < Magazine.SIZE; slot++) Assert.Equal(before[slot + 1], magazine.Serial(slot));
                Assert.True(seen.Add(magazine.Serial(Magazine.SIZE - 1)));
            }

            magazine.Refill();
            for (int slot = 0; slot < Magazine.SIZE; slot++) Assert.True(seen.Add(magazine.Serial(slot)));
        }

        /// <summary>A refill starts a level clean: no dissolve survives it.</summary>
        [Fact]
        public void RefillClearsEveryDissolve()
        {
            Magazine magazine = Build();
            for (int slot = 0; slot < Magazine.SIZE; slot++) magazine.Recolour(slot, (BallType)13);

            magazine.Refill();

            for (int slot = 0; slot < Magazine.SIZE; slot++)
            {
                Assert.Equal(0f, magazine.Slot(slot).Transmute);
                Assert.Equal(magazine.Slot(slot).Type, magazine.Slot(slot).FadingFrom);
            }
        }
    }
}
