using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.Levels;
using Prazsky.Core.Render;
using System;
using static BS3D.Tools.LevelGen.CampaignSet;

namespace BS3D.Tools.LevelGen
{
    /// <summary>
    /// <b>Bellows</b> (#1389), a prototype in no set: the Concertina (#1290) drawn as a level of the Big Top, four
    /// plates where the toy has three, so a shot into a band of glass lets the body out by a notch three times over.
    /// </summary>
    internal static partial class Program
    {
        //THE MECHANISM IS THE CONCERTINA'S, AND SO IS THE DRAWING (DrawStack, Prototype_Concertina.cs, whose header has
        //the rules it was drawn by and the owner's three rulings): square plates two courses thick from the glass down,
        //each a cell smaller, a ring of glass between each two flush with the lower one's rim, and a row of chains a
        //little longer than the gap. The glass taken, the plate under it drops until the chains are taut.
        //WHY IT IS HERE: the owner played the toy's third form and called it good, "a kind of cake", at 8 to 11 shots.
        //A level of the chapter needs about twice that (#1274), and the stack takes another plate.
        //
        //⚠ A FOURTH PLATE NEEDS A STIFFER SPRING THAN THE TOY'S. What hangs under the top ring is three plates where it
        //was two, on the chains of one gap, and a shot in a chain colour leaves half of those: at the builder's 15 Hz
        //that state held 31 sockets more than a twentieth of a ball open, the widest 0.088. A loaded socket opens with
        //about the inverse square of the frequency, so the level states 24 Hz (0.034), and nothing here needs a soft
        //socket: the notch a plate drops by is the slack drawn into its chains.
        //
        //MEASURED (the rest report at the level's own spring; Research/Level-Length/glass-core/ringshot.py writes the
        //level as it is after shots into its glass): eight states, none with a socket more than a twentieth of a ball
        //open. The whole level 0.006; the top ring gone 0.022, with the cyan chains 0.034, with the red petals over and
        //under it 0.045; every ring gone 0.020, with every cyan chain 0.024.
        //PLAYED (LevelGen --playfile=, 16 deals): 572 balls, 44 groups, 108 of glass, the lowest ball on level 4 of
        //18. With the glass every 6 or 8 and shots to spare every deal cleared, in 20 to 22 shots, ⚠ but anywhere from
        //11 to 32: a red or a yellow ball into a ring takes the petals over and under it with it, 184 balls of the 572,
        //and the model fires whatever it is dealt wherever it matches. Out of shots in 7 deals at 22 shots, 6 at 24,
        //3 at 26. No deal was lost at the line, ⚠ but it is played at it: after a shot the lowest hanging ball swung
        //under the line and back inside the rescue window, by up to 1.5 with the glass every 6 and by 4.7 at 26 shots
        //and the glass every 5. The sag gate at that budget: 0 of 5.

        private const byte BELLOWS_GRID = 17;

        //A plate's half-width, from the glass down, and the top plate's hub
        private static readonly float[] BELLOWS_PLATES = { 4.6f, 3.6f, 2.6f, 1.6f };
        private const float BELLOWS_HUB = 2.6f;

        //Four plates of PLATE_COURSES and three rings of glass of CORE_COURSES: even, as the field's depth is
        private const byte BELLOWS_DEPTH = 14;

        private static readonly Lazy<byte[,,]> BELLOWS = new(() =>
        {
            byte[,,] parts = new byte[BELLOWS_GRID, BELLOWS_GRID, BELLOWS_DEPTH];
            float axis = (BELLOWS_GRID - 1) * HALF + HALF;

            DrawStack(parts, BELLOWS_DEPTH, axis, axis, BELLOWS_PLATES, BELLOWS_HUB);
            return parts;
        });

        private static byte BellowsPart(int x, int z, int i) => BELLOWS.Value[x, z, BELLOWS_DEPTH - 1 - i];

        //The Concertina's colours: petals in red and yellow by turns round a white hub, the chains cyan on the sides
        //along x and magenta on the sides along z, which no plate wears
        private static BallType BellowsColour(int x, int z, int i)
        {
            switch (BellowsPart(x, z, i))
            {
                case CON_HUB: return BallType.Type4;
                case CON_GLASS: return BallType.Type4;      //glass: unread
                case CON_CHAIN_X: return BallType.Type5;
                case CON_CHAIN_Z: return BallType.Type6;
            }

            Centred(x, z, i, BELLOWS_GRID, out float dx, out float dz);
            return SilWedge(dx, dz, 4, 0.125f) % 2 == 0 ? BallType.Type1 : BallType.Type7;
        }

        private static Design Bellows() => new()
        {
            File = "Bellows.json",
            Name = "Bellows",
            Grid = BELLOWS_GRID,
            Depth = BELLOWS_DEPTH,
            FieldLevels = BIGTOP_FIELD_LEVELS,
            Scene = SceneKind.Circus,
            Sky = BIGTOP_SKY,
            Music = MUSIC_BIGTOP,
            Balls = BALLS_BIGTOP,
            Softness = new SoftnessSpec { Frequency = 24f, Damping = 0.6f },

            //The least budget at which no more than three of the probe's sixteen deals run out (its median and three
            //is 23, and six run out at 24), the glass every budget over five (the rule of 2026-12-06)
            Shots = 26,
            CeilingStep = 5,
            OccupiedBlock = (x, z, i, d) => BellowsPart(x, z, i) != CON_AIR,
            BlockColour = BellowsColour,
            BlockKind = (x, z, i, d) => BellowsPart(x, z, i) == CON_GLASS ? BallKind.Transparent : BallKind.Normal,
        };
    }
}
