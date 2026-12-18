using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Render;
using System;
using static BS3D.Tools.LevelGen.CampaignSet;

namespace BS3D.Tools.LevelGen
{
    /// <summary>
    /// <b>Druse</b> (#1278), a prototype in no set while the owner plays it in Grotto's place: a geode, a hollow ball of
    /// stone whose shell is eight thin petals parted by slits, closed at the bottom by a keystone, with crystals hanging
    /// inside from its lid. Shoot the keystone and the petals fall open towards the net.
    /// </summary>
    internal static partial class Program
    {
        //GROTTO AS IT SHIPS (LevelGen --play, 16 deals, 2026-12-17): 628 balls, 22 groups, five colours, cleared in 25 shots
        //(22 to 36) of 52, and 15 % of the rounds with nowhere to send the ball.
        //THE SECOND ROUND (2026-12-17), Grotto's crate in twenty stripes two cells wide glazed with windows round its cave of
        //stalactites (628 balls, 28 groups), was the owner's "Upravit" (2026-12-18): no physics. Bulb and Frond, of the same
        //staves, were "boring": vertical stripes shot until they fall, no tension, nothing swinging.
        //WHAT IS NEW:
        //  - A GEODE: a ball of stone cut flat by the glass, its lid (DRUSE_LID) solid on the glass in squares of two colours.
        //  - ITS SHELL IN EIGHT PETALS, one ball thick and parted by slits (DRUSE_SLIT) through which the crystals glint,
        //    each petal in four bands across it, three colours by turns: patches, not staves.
        //  - A KEYSTONE at the bottom (DRUSE_KEYSTONE), where the petals meet and hold one another closed.
        //  - CRYSTALS INSIDE, cyan and magenta, each a bead on a one-ball thread from the lid.
        //THE IDEA: a geode cracked open. While the keystone holds, the petals are a closed shell. Shot away, it lets every
        //petal hang from the lid by its own weight: they fall open and down towards the net, and sway, and what was a ball
        //is a flower of hanging petals the glass brings down. Shoot the keystone early for the crystals, or late, once the
        //petals are thinned.
        //MEASURED (LevelGen, 16 deals, 2026-12-18, in Grotto's entry at 41 shots and the glass every 8): 781 balls, 37 groups,
        //seven colours; all 16 cleared in 28 (24 to 32), the line crossed by 2.7 and won back, 0.4 close calls a deal. Sag 0
        //of 5; the widest socket at rest 0.049 of a ball open, where a petal meets the lid. Freed of the keystone, the
        //petals hang from the lid as a flower of tongues.
        //  ⚠ A PETAL ONE BALL THICK FALLS APART ON THE LATTICE: a shell 0.95 thick on a ball of 5.5 in eight petals was
        //    groups of two to seven balls; the slits took half the round. Six petals on a ball of 6.5, 1.25 thick, hold.
        //  ⚠ LONG PETALS ON A SHALLOW LID HANG OPEN: with the lid 1.5 deep, each petal hung on two or three cells of its rim,
        //    the widest socket stood 0.073 open at rest, and a keystone shot after 11 shots left the petals over the line
        //    (sag 1 of 5, one of 16 deals lost there). A lid 2.5 deep shortens the petals and widens their rim.

        private const byte DRUSE_GRID = 17;
        private const byte DRUSE_DEPTH = 17;
        private const byte DRUSE_FIELD = 25;

        //The ball: its radius and the depth (world units) of its centre under the glass, which cuts it flat
        private const float DRUSE_RADIUS = 6.5f;
        private const float DRUSE_CENTRE = 5.0f;

        //The lid: the solid top of the ball down to this depth, and its squares
        private const float DRUSE_LID = 2.5f;
        private const int DRUSE_LID_SQUARE = 3;

        //The shell: how thick, how many petals, and the slits' width between them (world units)
        private const float DRUSE_SHELL = 1.25f;
        private const int DRUSE_PETALS = 6;
        private const float DRUSE_SLIT = 1.5f;

        //The keystone: the shell's bottom beyond this angle from the top (degrees), thicker than the petals
        private const float DRUSE_KEYSTONE = 150f;
        private const float DRUSE_KEYSTONE_SHELL = 1.6f;

        //The petals' bands, as angles from the top (degrees): each petal's shell between one and the next is one band
        private static readonly float[] DRUSE_BANDS = { 80f, 105f, 128f };

        //The crystals: a thread from the lid at each of these places (world offsets, a quarter cell off the lattice so the
        //thread is one ball a course), down to DRUSE_CRYSTAL_END, where a bead of DRUSE_BEAD hangs
        private static readonly (float X, float Z)[] DRUSE_CRYSTALS =
        {
            (0.25f, 0.25f), (3.25f, 0.25f), (-2.75f, 0.25f), (0.25f, 3.25f), (0.25f, -2.75f),
        };
        private const float DRUSE_CRYSTAL_END = 7.4f;
        private const float DRUSE_BEAD = 0.95f;

        private static readonly BallType[] DRUSE_PETAL = { BallType.Type1, BallType.Type7, BallType.Type4 };   //red, yellow, white
        private static readonly BallType[] DRUSE_LID_COLOURS = { BallType.Type8, BallType.Type11 };         //black, silver
        private static readonly BallType[] DRUSE_CRYSTAL = { BallType.Type5, BallType.Type6 };              //cyan, magenta

        private static Design Druse() => new()
        {
            File = "Druse.json",
            Name = "Druse",
            Grid = DRUSE_GRID,
            Depth = DRUSE_DEPTH,
            FieldLevels = DRUSE_FIELD,
            Scene = SceneKind.Cavern,
            Sky = 13,
            Music = MUSIC_REVEAL,
            Balls = BALLS_REVEAL,
            Shots = 41,
            CeilingStep = 8,
            OccupiedBlock = (x, z, i, depth) => DrusePart(x, z, i, out _) != 0,
            BlockColour = DruseColour,
        };

        /// <summary>
        /// What a cell is: 0 nothing, 1 the lid, 2 a petal, 3 the keystone, 4 a crystal. A petal's index and band come out
        /// in <paramref name="which"/> (petal * 10 + band), a crystal's index likewise.
        /// </summary>
        private static int DrusePart(int x, int z, int i, out int which)
        {
            which = 0;
            Centred(x, z, i, DRUSE_GRID, out float dx, out float dz);
            float d = BelowGlass(i, DRUSE_DEPTH);
            float dy = d - DRUSE_CENTRE;
            float rho = MathF.Sqrt(dx * dx + dz * dz + dy * dy);

            for (int k = 0; k < DRUSE_CRYSTALS.Length; k++)
            {
                (float cx, float cz) = DRUSE_CRYSTALS[k];
                float ex = dx - cx, ez = dz - cz, ey = d - DRUSE_CRYSTAL_END;
                which = k;
                if (ex * ex + ez * ez + ey * ey <= DRUSE_BEAD * DRUSE_BEAD) return 4;
                if (ex * ex + ez * ez <= 0.4f * 0.4f && d > DRUSE_LID && d <= DRUSE_CRYSTAL_END) return 4;
            }
            which = 0;

            if (rho > DRUSE_RADIUS) return 0;
            if (d <= DRUSE_LID) return 1;

            float theta = MathF.Acos(Math.Clamp(-dy / MathF.Max(rho, 1e-4f), -1f, 1f)) * 180f / MathF.PI;
            if (theta >= DRUSE_KEYSTONE) return rho >= DRUSE_RADIUS - DRUSE_KEYSTONE_SHELL ? 3 : 0;
            if (rho < DRUSE_RADIUS - DRUSE_SHELL) return 0;

            //Which petal, and whether the cell lies in a slit between two
            float phi = MathF.Atan2(dz, dx);
            float slice = MathF.Tau / DRUSE_PETALS;
            float turned = (phi + MathF.PI) / slice;
            int petal = ((int)MathF.Floor(turned) % DRUSE_PETALS + DRUSE_PETALS) % DRUSE_PETALS;
            float fromSeam = MathF.Min(turned - MathF.Floor(turned), MathF.Ceiling(turned) - turned) * slice;
            float across = MathF.Sqrt(dx * dx + dz * dz) * MathF.Sin(MathF.Min(fromSeam, MathF.PI / 2f));
            if (across < DRUSE_SLIT * HALF) return 0;

            int band = 0;
            while (band < DRUSE_BANDS.Length && theta > DRUSE_BANDS[band]) band++;
            which = petal * 10 + band;
            return 2;
        }

        private static BallType DruseColour(int x, int z, int i)
        {
            switch (DrusePart(x, z, i, out int which))
            {
                case 1:
                    return DRUSE_LID_COLOURS[(x / DRUSE_LID_SQUARE + z / DRUSE_LID_SQUARE) % 2];
                case 2:
                    return DRUSE_PETAL[(which / 10 + which % 10) % DRUSE_PETAL.Length];
                case 3:
                    return DRUSE_LID_COLOURS[1];
                case 4:
                    return DRUSE_CRYSTAL[which == 0 ? 1 : 0];   //the middle one magenta, the four round it cyan
                default:
                    return DRUSE_PETAL[0];
            }
        }
    }
}
