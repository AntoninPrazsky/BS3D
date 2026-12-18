using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Render;
using System;
using static BS3D.Tools.LevelGen.CampaignSet;

namespace BS3D.Tools.LevelGen
{
    /// <summary>
    /// <b>Bulb</b> (#1278), a prototype in no set while the owner plays it in Onion's place: a whole bulb hung on a neck,
    /// roots under it, and eight small bulbs round it on one-ball strings, four high and four low, each a pendulum.
    /// </summary>
    internal static partial class Program
    {
        //ONION AS IT SHIPS (LevelGen --play, 16 deals, 2026-12-17): 959 balls, 15 groups, four colours, cleared in 13
        //shots (10 to 15) of 48, the line never nearer than 5.2. A whole sphere hangs from its top pole: 16 cells on the
        //glass carry 959 balls, 60 each.
        //THE SECOND ROUND (2026-12-17), half of Onion's bulb hung by its cut face, its layers wound into ten spiral staves
        //(1,113 balls, 41 groups, 15 of 16 cleared in 35), was the owner's "Upravit" (2026-12-18): "it looks nice, but it
        //is not fun at all - it is boring ... only boring shooting of colour into vertical slanted stripes ... nothing
        //interesting happens physically, there is no threat of a swing into the net". The one moment he liked: a green
        //came early and he had to move the gun in to hit the bulb's tip.
        //⚠ THE PLAY PROBE DOES NOT SEE IT: at its own budget the second round came within the line's reach as often as
        //Lamp does (0.8 close calls a deal, the line crossed by 2.8 and won back), and the owner felt no swing. What came
        //near the line was the whole body lowered by the glass. What sways is a STRAND: the sockets are critically damped
        //at 15 Hz, so a dense lattice moves as one rigid body and stops dead (ClusterStartSwing's measurement), and a bulb
        //on a neck two balls thick does not visibly lean when a scale goes (tried: 684 balls on a neck of radius 2.2).
        //⚠ A HOLLOW BULB ON EIGHT LEAVES (strips three balls wide from a ring on the glass) reads from the stand as
        //slanted stripes again: the camera frames the field's lowest courses, and the leaves fill the top of the frame.
        //WHAT IS KEPT: Onion's layers (a skin of scales, a white inside, a green heart) and the green tip at the bottom.
        //WHAT IS NEW:
        //  - THE BULB HANGS ON A NECK (BULB_NECK), its core the heart's green up to the glass, its ring in quarters of the
        //    lower scales' colours turned an eighth of a turn from the upper ones: four small groups high over the
        //    shoulder, the bulb's hinge.
        //  - THE SKIN IN EIGHT SCALES, an upper and a lower tier of four turned an eighth of a turn apart (a brick bond),
        //    not staves to the glass.
        //  - ROOTS under it, one-ball threads towards the net from the lower scales, which drop with their scale.
        //  - EIGHT SMALL BULBS ON ONE-BALL STRINGS round it (BULBLET_COUNT), every other one hung low, near the net: the
        //    strands that sway. Each is a skin of one colour round a green heart, the high ones in the upper scales'
        //    colours and the low ones in the lower scales', so the skin or the string drops one whole.
        //MEASURED (LevelGen, 16 deals, 2026-12-18, in Onion's entry at 38 shots and the glass every 8): 739 balls, 44
        //groups, six colours; 12 of 16 cleared in 33 (28 to 35), four out of shots, none lost at the line, which was
        //crossed by 2.1 and won back, 2.4 close calls a deal (Casket's 3.1, Lamp's 0.9; the second round's 0.8 came from
        //the glass lowering it, these from the low bulbs swinging: the glass every 7 or 9 moved them by a tenth). With
        //the low bulbs a course lower, 5.3 calls a deal. Sag 0 of 5. At rest the widest socket stands 0.057 of a ball
        //open, at the top of a high bulb's string (Brig's 0.050, the owner's rule a twentieth).

        private const byte BULB_GRID = 21;
        private const byte BULB_DEPTH = 20;
        private const byte BULB_FIELD = 24;

        //The bulb: its centre under the glass, its horizontal and vertical radii, the neck's radius, and the green core
        //up the axis (from the glass to the heart, and on to the bottom pole)
        private const float BULB_CENTRE = 5.6f;
        private const float BULB_RH = 4.3f;
        private const float BULB_RV = 3.2f;
        private const float BULB_NECK = 2.2f;
        private const float BULB_CORE = 0.8f;

        //Its layers, as a share of the ellipsoid's own radius: the heart inside this, the white inside that
        private const float BULB_HEART = 0.33f;
        private const float BULB_BULK = 0.68f;

        //The roots: how many, how far out from the axis, and how far under the glass they reach
        private const int BULB_ROOTS = 8;
        private const float BULB_ROOT_RING = 2.4f;
        private const float BULB_ROOT_END = 11.0f;

        //The small bulbs: how many round the bulb, how far out, their radius, the depths of their centres (high and low by
        //turns), and the share of their radius their heart fills
        private const int BULBLET_COUNT = 8;
        private const float BULBLET_OUT = 7.4f;
        private const float BULBLET_RADIUS = 1.7f;
        private static readonly float[] BULBLET_DEPTH = { 4.6f, 11.3f };
        private const float BULBLET_HEART = 0.56f;

        private static readonly BallType[] BULB_UPPER = { BallType.Type7, BallType.Type6 };   //yellow, magenta
        private static readonly BallType[] BULB_LOWER = { BallType.Type5, BallType.Type3 };   //cyan, blue
        private const BallType BULB_HEART_COLOUR = BallType.Type2;                           //green
        private const BallType BULB_BULK_COLOUR = BallType.Type4;                            //white

        private static Design Bulb() => new()
        {
            File = "Bulb.json",
            Name = "Bulb",
            Grid = BULB_GRID,
            Depth = BULB_DEPTH,
            FieldLevels = BULB_FIELD,
            Scene = SceneKind.Cavern,
            Sky = 13,
            Music = MUSIC_REVEAL,
            Balls = BALLS_REVEAL,
            Shots = 38,
            CeilingStep = 8,
            OccupiedBlock = (x, z, i, depth) => BulbCell(x, z, i) != 0,
            BlockColour = BulbColour,
        };

        /// <summary>The bulb's horizontal radius at a depth under the glass, 0 above or under it.</summary>
        private static float BulbRadiusAt(float d)
        {
            float v = (d - BULB_CENTRE) / BULB_RV;
            return v * v < 1f ? BULB_RH * MathF.Sqrt(1f - v * v) : 0f;
        }

        /// <summary>A point a quarter cell off the lattice in x and z, so a string through it is one ball on every course.
        /// </summary>
        private static (float x, float z) OnString(float x, float z) => (MathF.Round(x) + 0.25f, MathF.Round(z) + 0.25f);

        private static (float x, float z) BulbRootAxis(int k)
        {
            float a = (k + HALF) * MathF.Tau / BULB_ROOTS;
            return OnString(BULB_ROOT_RING * MathF.Cos(a), BULB_ROOT_RING * MathF.Sin(a));
        }

        private static (float x, float z) BulbletAxis(int k)
        {
            float a = (k + HALF) * MathF.Tau / BULBLET_COUNT;
            return OnString(BULBLET_OUT * MathF.Cos(a), BULBLET_OUT * MathF.Sin(a));
        }

        /// <summary>
        /// What a cell is: 0 nothing, 1 the bulb or its neck, 2 a root, 3 a small bulb, 4 a small bulb's string. The small
        /// bulb's index comes out in <paramref name="which"/>.
        /// </summary>
        private static int BulbCell(int x, int z, int i, out int which)
        {
            which = -1;
            Centred(x, z, i, BULB_GRID, out float dx, out float dz);
            float d = BelowGlass(i, BULB_DEPTH);
            float r = MathF.Sqrt(dx * dx + dz * dz);

            float rb = BulbRadiusAt(d);
            if (rb > 0f && r <= rb) return 1;
            if (d <= BULB_CENTRE && r <= BULB_NECK) return 1;

            for (int k = 0; k < BULB_ROOTS; k++)
            {
                (float ax, float az) = BulbRootAxis(k);
                float ex = dx - ax, ez = dz - az;
                if (ex * ex + ez * ez <= 0.4f * 0.4f && d > BULB_CENTRE && d <= BULB_ROOT_END) return 2;
            }

            for (int k = 0; k < BULBLET_COUNT; k++)
            {
                (float bx, float bz) = BulbletAxis(k);
                float ex = dx - bx, ez = dz - bz, ey = d - BULBLET_DEPTH[k % 2];
                which = k;
                if (ex * ex + ez * ez + ey * ey <= BULBLET_RADIUS * BULBLET_RADIUS) return 3;
                if (ex * ex + ez * ez <= 0.4f * 0.4f && d <= BULBLET_DEPTH[k % 2]) return 4;
            }

            which = -1;
            return 0;
        }

        private static int BulbCell(int x, int z, int i) => BulbCell(x, z, i, out _);

        private static BallType BulbColour(int x, int z, int i)
        {
            int part = BulbCell(x, z, i, out int k);
            Centred(x, z, i, BULB_GRID, out float dx, out float dz);
            float d = BelowGlass(i, BULB_DEPTH);
            float r = MathF.Sqrt(dx * dx + dz * dz);

            if (part == 2 || part == 4) return BULB_BULK_COLOUR;   //a root, a string

            if (part == 3)
            {
                //A small bulb: a green heart in a skin of one colour, the high ones in the upper scales' colours and the low
                //ones in the lower scales', so the whole reads as one bulb's two tiers
                (float bx, float bz) = BulbletAxis(k);
                float ex = dx - bx, ez = dz - bz, ey = d - BULBLET_DEPTH[k % 2];
                if (ex * ex + ez * ez + ey * ey <= BULBLET_HEART * BULBLET_HEART * BULBLET_RADIUS * BULBLET_RADIUS)
                    return BULB_HEART_COLOUR;
                return k % 2 == 0 ? BULB_UPPER[(k / 2) % 2] : BULB_LOWER[(k / 2) % 2];
            }

            //The bulb: the green core up the axis and the heart, the white inside, the skin in scales
            if (r <= BULB_CORE) return BULB_HEART_COLOUR;
            float v = (d - BULB_CENTRE) / BULB_RV;
            float rho = MathF.Sqrt((r / BULB_RH) * (r / BULB_RH) + v * v);
            if (rho <= BULB_HEART) return BULB_HEART_COLOUR;
            if (rho <= BULB_BULK) return BULB_BULK_COLOUR;

            //The neck's ring and the lower scales in the lower tier's colours, an eighth of a turn round from the upper scales
            float turns = MathF.Atan2(dz, dx) / MathF.Tau + 0.5f;
            int lower = (int)MathF.Floor(turns * 4f + 0.5f) % 2;
            if (BulbRadiusAt(d) <= 0f || r > BulbRadiusAt(d)) return BULB_LOWER[lower];
            if (d <= BULB_CENTRE) return BULB_UPPER[(int)MathF.Floor(turns * 4f) % 2];
            return BULB_LOWER[lower];
        }
    }
}
