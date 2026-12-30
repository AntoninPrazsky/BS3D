using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// <b>Resting a thing on a slope</b> (#938). The savanna planted its flat-bottomed dressing at the height of the ground
    /// under its centre and then tipped it by a random lean: on a slope the downhill side hung in the air and the lean lifted the
    /// edge of the flat underside clear of the earth — the owner's "unnatural positions and rotations" in the chapter intro.
    /// Measured on the shipped plain (<c>sceneseed</c> 0 to 4): 36 of 60 fallen trees had an end more than 0.3 units above the
    /// ground and 44 an end more than 0.3 under it, up to 1.9 either way on a log a metre thick, and the kopjes' lesser rocks
    /// showed their flat orange undersides over the grass.
    /// <para>
    /// Both are answered here as the plain's trees were by <c>SavannaScatter.LowestUnder</c> (#658): from the ground itself.
    /// <see cref="RestHeight"/> puts a solid with a flat underside where its whole underside rim is under the ground, whatever
    /// the slope and the lean it was given; <see cref="LayLog"/> lays a stick along the ground, pitched to the slope under it
    /// and sunk, instead of level at the height of its middle. <see cref="LayAlong"/> is the one that takes the log's own body, bend
    /// and all, and the slope across it too: the forest's and the aurora's logs and the tropical beach's driftwood lie by it.
    /// <see cref="SeatStone"/> seats a stone that must not go under with its rim: the forest's and the aurora's boulders, the meadow's stones, the
    /// tropical waterline's rocks and the stones of the banks <see cref="IslandBermPlanting"/> plants. Pure
    /// functions of a ground height, so a test holds them without a device.
    /// </para>
    /// </summary>
    public static class GroundSettling
    {
        /// <summary>How many points round an underside's rim are asked of the ground.</summary>
        public const int RIM_SAMPLES = 16;

        /// <summary>How many points along a log are asked of the ground.</summary>
        public const int LOG_SAMPLES = 9;

        /// <summary>
        /// The height to stand a solid with a flat underside at, so that its whole underside rim is <paramref name="burial"/>
        /// under the ground. The rim is a circle of <paramref name="rimRadius"/> in the solid's own frame (at the scale 1 of
        /// <paramref name="orientation"/>), carried to the world by <paramref name="orientation"/> — its scale, lean and
        /// yaw, translation left out — so a tipped solid is asked about where its tipped rim really lies. Its pivot is the
        /// centre of the underside.
        /// </summary>
        public static float RestHeight(Func<float, float, float> ground, float x, float z, float rimRadius, Matrix orientation, float burial)
        {
            float rest = ground(x, z);
            for (int k = 0; k < RIM_SAMPLES; k++)
            {
                float around = MathHelper.TwoPi * k / RIM_SAMPLES;
                Vector3 rim = Vector3.TransformNormal(new Vector3(MathF.Cos(around) * rimRadius, 0f, MathF.Sin(around) * rimRadius), orientation);
                rest = MathF.Min(rest, ground(x + rim.X, z + rim.Z) - rim.Y);
            }
            return rest - burial;
        }

        /// <summary>
        /// The height to stand a solid with a flat underside at when it perches on something rather than sinking into the ground: the
        /// highest point of the support under its tipped rim, less <paramref name="embed"/>, so it sits on the top of what carries it
        /// and its edge overhangs where the support falls away. <paramref name="support"/> is the height of what it stands on at a spot,
        /// or <see cref="float.NegativeInfinity"/> where there is none (the rim carried past the edge of a rock). <see cref="float.NaN"/>
        /// when no point of the rim and its centre is supported: the caller rests it on the ground instead.
        /// </summary>
        public static float PerchHeight(Func<float, float, float> support, float x, float z, float rimRadius, Matrix orientation, float embed)
        {
            float perch = support(x, z);
            for (int k = 0; k < RIM_SAMPLES; k++)
            {
                float around = MathHelper.TwoPi * k / RIM_SAMPLES;
                Vector3 rim = Vector3.TransformNormal(new Vector3(MathF.Cos(around) * rimRadius, 0f, MathF.Sin(around) * rimRadius), orientation);
                perch = MathF.Max(perch, support(x + rim.X, z + rim.Z) - rim.Y);
            }
            return float.IsNegativeInfinity(perch) ? float.NaN : perch - embed;
        }

        //A seated stone's rim lies this far under the ground at the least, at the stone's scale 1: what the ground's own edges
        //between the points asked can fall away by
        private const float STONE_BURIAL = 0.03f;

        //What a stone keeps of the lean it was planted with, over the slope: all of it where it can, less where it would show too little
        private static readonly float[] STONE_LEANS = { 1f, 0.75f, 0.5f };

        /// <summary>
        /// Seats a stone with a flat underside on sloping ground (#1453), so that its whole rim is in the ground and the stone is
        /// not: it keeps its spot, its turn and its width and is <b>tilted to the slope</b> under it, the lean it was planted with kept as a lean
        /// from the slope's own normal, and only then let down until no part of its rim is over the ground. ⚠ Let down alone (<see cref="RestHeight"/>)
        /// a wide stone goes under with its rim: of the aurora's 12,000 boulders in 200 plantings, 355 had nothing left over the snow.
        /// <para>
        /// It shows what it showed as it was planted, up to its own height (more than that was the gap under it), and
        /// <paramref name="least"/> at the least. Where it would show less it is raised as far as its rim lets it, then
        /// leans less, and what is still missing it is grown taller by where it stands, along its own axis alone. ⚠ Its own Y is then the longer of the
        /// matrix's rows, so its size is read off the X row and its reach off both. The shaders a seated stone is drawn with light it as the shape it is, however far
        /// it is grown (<c>CofactorNormal.fxh</c>, by the matrix's cofactors: the instanced, the plants' and the palms'); one that turned a normal by the matrix itself would not.
        /// </para>
        /// </summary>
        /// <param name="planted">Where it was planted: a scale, a turn, a lean and a spot.</param>
        /// <param name="stone">The stone's own points at scale 1, the rim of its flat underside at y = 0 among them in order round it
        /// (<see cref="RockMesh.SurfacePoints"/>).</param>
        /// <param name="least">What it shows over the ground at the least, in world units.</param>
        /// <param name="lowest">The ground as it is drawn, the lowest it is at a point: what the rim lies under.</param>
        /// <param name="highest">The highest it is drawn at a point: what the stone shows over. The same function where one grid draws the ground.</param>
        /// <param name="near">Where <paramref name="highest"/> is dear to ask: a cheaper height, nowhere over it (<see cref="Shows"/>).
        /// It changes no answer.</param>
        internal static Matrix SeatStone(Matrix planted, IReadOnlyList<Vector3> stone, float least,
            Func<float, float, float> lowest, Func<float, float, float> highest, Func<float, float, float> near = null)
        {
            float scale = planted.Right.Length(), x = planted.M41, z = planted.M43;
            var rim = new List<Vector3>();
            float height = 0f, reach = 0f;
            foreach (Vector3 point in stone)
            {
                height = MathF.Max(height, point.Y);
                if (point.Y != 0f) continue;
                rim.Add(point);
                reach += point.Length();
            }
            reach *= scale / rim.Count;

            //The slope of the plane that fits the ground under it best: over a ring at the rim and one half as wide, whose own sums
            //are even all round, so each way's slope is asked by itself
            float slopeX = 0f, slopeZ = 0f, weight = 0f;
            for (int ring = 1; ring <= 2; ring++)
                for (int k = 0; k < RIM_SAMPLES; k++)
                {
                    float around = MathHelper.TwoPi * k / RIM_SAMPLES;
                    float dx = MathF.Cos(around) * reach * ring * 0.5f, dz = MathF.Sin(around) * reach * ring * 0.5f, y = lowest(x + dx, z + dz);
                    slopeX += dx * y;
                    slopeZ += dz * y;
                    weight += dx * dx;
                }
            Matrix tilt = Turn(Vector3.Up, Vector3.Normalize(new Vector3(-slopeX / weight, 1f, -slopeZ / weight)));

            Matrix turned = planted;
            turned.Translation = Vector3.Zero;
            Vector3 axis = Vector3.Normalize(planted.Up);
            float shows = MathF.Max(least, MathF.Min(height * scale, Shows(planted, stone, highest, near)));

            Matrix world = planted;
            foreach (float kept in STONE_LEANS)
            {
                world = turned * Turn(axis, Vector3.Normalize(Vector3.Lerp(Vector3.Up, axis, kept))) * tilt;
                float rest = RimRest(world, rim, x, z, lowest) - STONE_BURIAL * scale;
                world.Translation = new Vector3(x, MathF.Min(planted.M42, rest), z);
                float missing = shows - Shows(world, stone, highest, near, shows);
                if (missing <= 0f) return world;
                world.M42 = MathF.Min(world.M42 + missing, rest);
                if (Shows(world, stone, highest, near, shows) >= shows - 1e-4f) return world;
            }

            //Taller by as little as it takes. The ground under its crown moves as it grows, so the height is searched for
            Vector3 up = world.Up;
            float under = 1f, over = 1.25f;
            for (world.Up = up * over; over < STONE_TALLEST && Shows(world, stone, highest, near, shows) < shows; world.Up = up * over)
            {
                under = over;
                over *= 1.25f;
            }
            for (int step = 0; step < 10; step++)
            {
                float half = (under + over) * 0.5f;
                world.Up = up * half;
                if (Shows(world, stone, highest, near, shows) < shows) under = half; else over = half;
            }
            world.Up = up * over;
            return world;
        }

        //Where the search for a grown stone's height gives up, in its own heights: never met (2.7 is the most of 200 plantings, on the aurora's snow)
        private const float STONE_TALLEST = 8f;

        /// <summary>How far over <paramref name="ground"/> a stone stands where it stands highest; below nought, all of it is under.
        /// Asked from its crown down, and where a cheaper height nowhere over the ground is given (<paramref name="near"/>), the ground
        /// itself only at the points that stand higher over that than any so far does over the ground.
        /// The first point that shows <paramref name="enough"/> is the answer, for whoever asks no more.</summary>
        internal static float Shows(Matrix world, IReadOnlyList<Vector3> stone, Func<float, float, float> ground, Func<float, float, float> near = null,
            float enough = float.PositiveInfinity)
        {
            float shows = float.NegativeInfinity;
            for (int k = stone.Count - 1; k >= 0 && shows < enough; k--)
            {
                Vector3 at = Vector3.Transform(stone[k], world);
                if (near == null || at.Y - near(at.X, at.Z) > shows) shows = MathF.Max(shows, at.Y - ground(at.X, at.Z));
            }
            return shows;
        }

        //The height a rim turned by <paramref name="turned"/> stands at with its highest part on the ground: its points and the middles
        //of its sides, since a side is as long as a cell of the finest grid is wide
        private static float RimRest(Matrix turned, List<Vector3> rim, float x, float z, Func<float, float, float> ground)
        {
            float rest = float.PositiveInfinity;
            Vector3 last = Vector3.TransformNormal(rim[^1], turned);
            foreach (Vector3 point in rim)
            {
                Vector3 at = Vector3.TransformNormal(point, turned), middle = (last + at) * 0.5f;
                rest = MathF.Min(rest, MathF.Min(ground(x + at.X, z + at.Z) - at.Y, ground(x + middle.X, z + middle.Z) - middle.Y));
                last = at;
            }
            return rest;
        }

        //The shortest turn from one direction to another, both of unit length
        private static Matrix Turn(Vector3 from, Vector3 to)
        {
            Vector3 about = Vector3.Cross(from, to);
            float sine = about.Length();
            return sine < 1e-6f ? Matrix.Identity : Matrix.CreateFromAxisAngle(about / sine, MathF.Atan2(sine, Vector3.Dot(from, to)));
        }

        /// <summary>
        /// Lays a stick that lies along its own +X (a fallen log) on the ground: the pitch to turn it about its Z by (positive
        /// raises +X; applied before the yaw) and the height of its pivot. <paramref name="yaw"/> is the
        /// <c>Matrix.CreateRotationY</c> angle it is turned by afterwards, which sends +X to <c>(cos yaw, 0, -sin yaw)</c>.
        /// The pitch is the ground's own slope along that line (its height a half length either side of the pivot); the
        /// pivot is where the underside — <paramref name="underside"/> under the pivot's line, a negative number — touches
        /// the lowest point of the run and is <paramref name="sink"/> into the ground there, and everywhere else the ground
        /// rises round it, so no part of the log hangs in the air.
        /// </summary>
        /// <param name="length">End to end, at the log's scale.</param>
        /// <param name="underside">Where the underside lies against the pivot's height, in the log's own frame, at its scale.</param>
        /// <param name="sink">How far the underside is pressed into the lowest point, in world units.</param>
        public static (float Pitch, float Y) LayLog(Func<float, float, float> ground, float x, float z, float yaw, float length, float underside, float sink)
        {
            float dx = MathF.Cos(yaw), dz = -MathF.Sin(yaw);
            float pitch = 0f;
            for (int pass = 0; pass < 3; pass++)
            {
                float half = length * 0.5f * MathF.Cos(pitch);
                float rise = ground(x + dx * half, z + dz * half) - ground(x - dx * half, z - dz * half);
                pitch = MathF.Atan2(rise, 2f * half);
            }

            //The underside against the ground along the run: the pivot goes where the underside meets the ground first
            float rest = float.MaxValue;
            for (int k = 0; k < LOG_SAMPLES; k++)
            {
                float t = k / (LOG_SAMPLES - 1f) - 0.5f;
                float along = length * t * MathF.Cos(pitch);
                float line = length * t * MathF.Sin(pitch) + underside;
                rest = MathF.Min(rest, ground(x + dx * along, z + dz * along) - line);
            }
            return (pitch, rest - sink);
        }

        /// <summary>
        /// Lays a planted log along the ground under it (#1439): it keeps its spot, its size and its heading, takes the slope of the ground
        /// along itself and across, and is let down until no part of its underside is over the ground (<see cref="Highest"/>). The
        /// one copy of the rule for every log that is drawn as a <see cref="DeadwoodMesh"/> and laid by its own <see cref="DeadwoodMesh.Body"/>.
        /// </summary>
        /// <param name="planted">Where it was planted: its spot, its size and its heading are read off it, its height and its tilt are not.</param>
        /// <param name="body">The log at scale 1.</param>
        /// <param name="sunk">How far its middle is let down into the ground at the least, at scale 1.</param>
        /// <param name="ground">The ground as it is drawn.</param>
        internal static Matrix LayAlong(Matrix planted, Slab[] body, float sunk, Func<float, float, float> ground)
        {
            float scale = new Vector3(planted.M11, planted.M12, planted.M13).Length(), x = planted.M41, z = planted.M43;
            Vector2 along = Vector2.Normalize(new Vector2(planted.M11, planted.M13)), side = new(-along.Y, along.X);

            //The slope of the line that fits the ground under it best, and the ground's own slope across it at its middle
            const int STEPS = 8;
            float half = body[^1].OffsetX * scale, slope = 0f, weight = 0f;
            for (int i = 1; i <= STEPS; i++)
            {
                float d = half * i / STEPS;
                slope += d * (ground(x + along.X * d, z + along.Y * d) - ground(x - along.X * d, z - along.Y * d));
                weight += 2f * d * d;
            }
            slope /= weight;
            float across = (ground(x + side.X, z + side.Y) - ground(x - side.X, z - side.Y)) * 0.5f;

            Vector3 right = Vector3.Normalize(new Vector3(along.X, slope, along.Y));
            Vector3 back = Vector3.Normalize(Vector3.Cross(right, new Vector3(-slope * along.X - across * side.X, 1f, -slope * along.Y - across * side.Y)));

            Matrix world = Matrix.Identity;
            world.Right = right * scale;
            world.Up = Vector3.Cross(back, right) * scale;
            world.Backward = back * scale;
            world.Translation = new Vector3(x, ground(x, z), z);
            world.M42 -= MathF.Max(sunk * scale, Highest(world, body, ground));
            return world;
        }

        /// <summary>How far over <paramref name="ground"/> the underside of a lying log is where it is highest; below nought, it is in
        /// the ground all along.</summary>
        internal static float Highest(Matrix log, Slab[] body, Func<float, float, float> ground)
        {
            float scale = new Vector3(log.M11, log.M12, log.M13).Length(), highest = float.NegativeInfinity;
            foreach (Slab slab in body)
            {
                Vector3 axis = Vector3.Transform(new Vector3(slab.OffsetX, (slab.Bottom + slab.Top) * 0.5f, slab.OffsetZ), log);
                highest = MathF.Max(highest, axis.Y - slab.Radius * scale - ground(axis.X, axis.Z));
            }
            return highest;
        }
    }
}
