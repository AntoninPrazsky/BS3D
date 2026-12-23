using Microsoft.Xna.Framework;
using Prazsky.BS3D;
using System;

namespace BS3D.Screens
{
    /// <summary>
    /// The geometry of the front end's lens and the gun: the pass at the gun (#1040), where the lens stands and what it looks at,
    /// as a pure function of where the gun stands and how far the pass has got; and, on the wide turn, which side of the gun it
    /// opens from and how it keeps the gun whole (#1398). No device and no state, so the rules the pass must
    /// keep — a stand-off from the gun, never inside the cluster's bounding sphere, never past the scene's open ground —
    /// are held by tests (<c>GunPassTests</c>) and not by a reader's care.
    /// <para>
    /// <b>The lens turns round the gun on its outer side.</b> The gun stands outside the cluster's footprint by at least four
    /// units (<see cref="Prazsky.BS3D.GameCameraFit"/> holds it that far), so a lens circling the gun at a stand-off keeps well
    /// clear of the cluster while it is on the side away from the axis. The arc is therefore centred <i>behind</i> the gun,
    /// where a player's own lens stands, and runs <see cref="SWEEP"/> across it: from beside the gun, round its breech, to
    /// beside it again on the other side. The inner half of a full circle is never flown: it goes in under the cluster's
    /// footprint, and the pass has no business there. <see cref="KeepClear"/> is the guarantee for a map whose bounding sphere
    /// reaches further than the footprint says.
    /// </para>
    /// </summary>
    internal static class GunPass
    {
        /// <summary>
        /// How far round the gun the lens turns across the whole pass, radians: 180 degrees, from directly beside the gun on one
        /// flank, round over its breech, to directly beside it on the other. Enough to read as turning round the gun (both flanks
        /// in profile and the breech between them), and no further: past 90 degrees to either side the lens comes in towards the
        /// cluster's side of the gun, where a 220 degree sweep was photographed skimming the cluster's lowest balls (#1040).
        /// </summary>
        public static readonly float SWEEP = MathHelper.ToRadians(180f);

        /// <summary>
        /// How far over the trunnions the lens looks: the loading window sits on the barrel's top face and the round in it is
        /// the detail the pass comes to see, so the aim is a little above the pins, which also lets the gun stand low in the frame
        /// with the cluster over it.
        /// </summary>
        public const float TARGET_LIFT = 1.2f;

        /// <summary>
        /// The lens and its aim at <paramref name="progress"/> of the sweep (0 at its start, 1 at its end).
        /// </summary>
        /// <param name="gun">The gun's trunnions in the world.</param>
        /// <param name="standOff">The horizontal distance of the lens from the trunnions.</param>
        /// <param name="lift">How far over the trunnions the lens stands.</param>
        /// <param name="direction">+1 or -1: which way round the gun the sweep runs.</param>
        /// <param name="progress">How far through the sweep, 0 to 1.</param>
        public static void Pose(Vector3 gun, float standOff, float lift, float direction, float progress,
            out Vector3 position, out Vector3 target)
        {
            Vector3 outward = Outward(gun);
            Vector3 tangent = new(-outward.Z, 0f, outward.X);

            //Zero behind the gun, along the outward line from the axis through it
            float bearing = direction * SWEEP * (progress - 0.5f);

            position = gun + (outward * MathF.Cos(bearing) + tangent * MathF.Sin(bearing)) * standOff + Vector3.Up * lift;
            target = gun + Vector3.Up * TARGET_LIFT;
        }

        /// <summary>
        /// Which way round the gun the sweep should run for a lens that stands at <paramref name="lens"/> when the pass
        /// begins: the way that starts it on the side of the gun the lens is already on, so the approach swings the shorter
        /// way round the island instead of across it. +1 or -1.
        /// </summary>
        public static float DirectionFrom(Vector3 gun, Vector3 lens)
        {
            Vector3 outward = Outward(gun);
            Vector3 tangent = new(-outward.Z, 0f, outward.X);

            //A sweep of direction d starts at bearing -d * SWEEP / 2, whose sine is -d times a positive number, so the start
            //is on the side of the lens when d is minus the side's sign
            float side = Vector3.Dot(lens - gun, tangent);

            return side >= 0f ? -1f : 1f;
        }

        /// <summary>
        /// How far round the island from the gun the front end's lens opens, against the way it turns (#1398): across the drain
        /// from the gun and 20 degrees short of straight opposite it. From there a flat level's picture is open to the lens (from
        /// the gun's own side it would be too, but there the gun stands under the lens; a quarter turn off, a flat level is its
        /// edge), the gun stands on the far rim, whole in any window, turned enough that its aim reads, and between the entries
        /// and the title. The wide turn then carries it towards the entries, which it reaches as the first excursion begins.
        /// Photographed at 160, 150, 135 and 120 degrees at 16:9 and 2.4:1: at 135 and under the turn passes the picture's edge,
        /// and the gun goes behind the entries at 16:9, before the first excursion takes the lens away.
        /// </summary>
        public static readonly float OPENING_SWING = MathHelper.ToRadians(160f);

        /// <summary>The bearing the wide turn opens at for a gun standing at <paramref name="gun"/> (<see cref="OPENING_SWING"/>).
        /// A <paramref name="gun"/> on the axis, for no gun at all, counts as standing where a level starts it, towards +Z.</summary>
        public static float OpeningBearing(Vector3 gun)
        {
            Vector3 outward = Outward(gun);

            return MathF.Atan2(outward.Z, outward.X) - OPENING_SWING;
        }

        //How much of the frame's half-height below its middle the near gun's feet may take, and the same above it for what hangs;
        //and how far (radians) before the feet would pass that the aim begins to give, so the turn meets it at no corner
        private const float WHOLE_SHARE = 0.94f;
        private static readonly float WHOLE_EASE = MathHelper.ToRadians(3f);

        /// <summary>
        /// How far under <paramref name="aimY"/> the wide turn has to aim for the gun to stand in the frame whole (#1398), in
        /// world units at the island's axis: 0 while the gun is anywhere but on the near rim. The lens looks slightly up from
        /// level with the map's middle, so a gun on the rim under it is cut at the foot, more the wider the window (the lens
        /// stands nearer): at 2.4:1 only its barrel showed. Lowering the aim shows the carriage and raises what hangs, which
        /// has the room; it stops where the top of that (<paramref name="topY"/>) would leave the frame, because the map comes
        /// first: under the deepest maps, hung highest, the near gun is still cut (how many: docs/game-shell/menu-camera.md).
        /// </summary>
        /// <param name="lens">Where the wide turn's lens stands.</param>
        /// <param name="aimY">The height it aims at over the axis.</param>
        /// <param name="topY">The highest thing over the axis the frame must keep: the glass over the map.</param>
        /// <param name="topReach">How far off the axis, towards the lens, it is kept: the nearer it stands, the higher in the frame.</param>
        /// <param name="gun">The gun's trunnions.</param>
        /// <param name="fieldOfView">The lens's vertical field of view.</param>
        public static float AimDrop(Vector3 lens, float aimY, float topY, float topReach, Vector3 gun, float fieldOfView)
        {
            float distance = MathF.Sqrt(lens.X * lens.X + lens.Z * lens.Z);
            if (distance < 1e-3f) return 0f;

            //The nearest the carriage comes to the lens along its look: a wheel, or a foot of the trail, which points outwards
            Vector3 towards = new(lens.X / distance, 0f, lens.Z / distance);
            Vector3 outward = Outward(gun);
            float along = Vector3.Dot(outward, towards);
            float across = MathF.Abs(outward.X * towards.Z - outward.Z * towards.X);
            float reach = MathF.Max(CannonRig.StandReach, along * CannonRig.TrailReach + across * CannonRig.TrailSpread);

            float depth = MathF.Max(1f, distance - gun.X * towards.X - gun.Z * towards.Z - reach);
            float foot = MathF.Atan2(gun.Y - CannonRig.StandHeight - lens.Y, depth);

            //Pitches of the look, up positive: what it is, the highest that keeps the feet, the lowest that keeps the top
            float share = MathF.Atan(MathF.Tan(fieldOfView * 0.5f) * WHOLE_SHARE);
            float asked = MathF.Atan2(aimY - lens.Y, distance);
            float lowest = MathF.Min(asked, MathF.Atan2(topY - lens.Y, MathF.Max(1f, distance - topReach)) - share);

            float pitch = MathF.Max(lowest, asked - Eased(asked - foot - share));

            return aimY - lens.Y - MathF.Tan(pitch) * distance;
        }

        //The positive part of x with its corner rounded over WHOLE_EASE either side: never less than it, smooth in it
        private static float Eased(float x)
        {
            if (x <= -WHOLE_EASE) return 0f;
            if (x >= WHOLE_EASE) return x;

            return (x + WHOLE_EASE) * (x + WHOLE_EASE) / (4f * WHOLE_EASE);
        }

        /// <summary>The horizontal unit vector from the axis out through the gun; straight back where the gun stands on the axis.</summary>
        private static Vector3 Outward(Vector3 gun)
        {
            Vector3 outward = new(gun.X, 0f, gun.Z);

            return outward.LengthSquared() < 1e-6f ? Vector3.Backward : Vector3.Normalize(outward);
        }

        /// <summary>
        /// The lens pushed out of a sphere it must not be inside, straight away from the sphere's centre: the cluster's
        /// bounding sphere plus the pass's air (#408). Continuous in the lens, so a lens skimming the sphere slides round it
        /// and never jumps. A lens exactly at the centre goes out along the back axis.
        /// </summary>
        public static Vector3 KeepClear(Vector3 lens, Vector3 centre, float radius)
        {
            Vector3 away = lens - centre;
            float distance = away.Length();

            if (distance >= radius) return lens;
            if (distance < 1e-4f) return centre + Vector3.Backward * radius;

            return centre + away * (radius / distance);
        }

        /// <summary>
        /// The lens brought in, horizontally, to <paramref name="openRadius"/> of the axis where it stands further out: the
        /// scene's open ground (#1039), whose edge is a city's first facade. Infinity or a non-positive radius leaves it.
        /// </summary>
        public static Vector3 KeepInside(Vector3 lens, float openRadius)
        {
            if (!float.IsFinite(openRadius) || openRadius <= 0f) return lens;

            float reach = MathF.Sqrt(lens.X * lens.X + lens.Z * lens.Z);
            if (reach <= openRadius) return lens;

            float scale = openRadius / reach;

            return new Vector3(lens.X * scale, lens.Y, lens.Z * scale);
        }
    }
}
