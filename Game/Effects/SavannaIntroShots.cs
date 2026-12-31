using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;

namespace BS3D.Effects
{
    /// <summary>
    /// The savanna's own shots for a chapter intro's prologue (#559): the plain from above with the arena and
    /// its ring of campfires in it, a slow walk round a baobab, a track past an acacia in its grove, and last
    /// <b>the grass home</b> (<see cref="SavannaLanding"/>, #1108), a run low over the grass among the trees that
    /// lands on the gameplay pose, so no tour leg follows; where no flight home is clear, the tour's last leg
    /// follows the acacia as it did. The spline it replaces circled the arena at stand-off
    /// height and turned to the campfire and back, which the owner read as neck-breaking turns; the plain's
    /// own things — #451's baobabs and acacias — stand a hundred units and more out, where it never went.
    /// <para>
    /// <b>Built off the planting on screen</b> (<see cref="SceneRenderer.SavannaPlanting"/>, rolled per launch
    /// and pinned by <c>sceneseed=</c>): the subjects are its own <see cref="SavannaScatter.Baobabs"/> and
    /// <see cref="SavannaScatter.Acacias"/>, and every path is held against everything it planted
    /// (<see cref="SavannaScatter.Solids"/>) before it is taken. Heights come off <see cref="SceneRenderer.SavannaGroundHeight"/>, the mirror the
    /// plants stand on. Built once when the intro begins; nothing here runs per frame.
    /// </para>
    /// </summary>
    internal static class SavannaIntroShots
    {
        //The plain: the establishing dolly in from the rise towards the arena, over the highest ground.
        private const float PLAIN_FROM = 215f;
        private const float PLAIN_TO = 175f;
        private const float PLAIN_ABOVE_FROM = 34f;
        private const float PLAIN_ABOVE_TO = 27f;
        private const float PLAIN_SECONDS = 3.4f;

        //The baobab: an arc of this many radians round the tree at its reach plus this much air, a man's
        //height rising a little, the lens on the upper trunk where the branches spread.
        private const float BAOBAB_AIR = 11f;
        private const float BAOBAB_ARC_RADIANS = 0.9f;
        private const float BAOBAB_ABOVE_FROM = 2.4f;
        private const float BAOBAB_ABOVE_TO = 4.2f;
        private const float BAOBAB_SECONDS = 3.2f;

        //The acacia: a lateral track this long, this much air off the crown's edge, low so the umbrella
        //crown stands against the sky, the lens held on the crown — the grove behind slides past it.
        private const float ACACIA_AIR = 9f;
        private const float ACACIA_TRACK = 22f;
        private const float ACACIA_ABOVE = 2.2f;
        private const float ACACIA_SECONDS = 3.2f;
        private const float GROVE_REACH = 28f;

        //The acacia against the sun (#1435): the track laid on the far side of the tree from the sun, or this many degrees round
        //from there where something stands in its way, so the crown and its boughs break the disc and its shafts come through
        //them; flown so only where this much of the disc is seen past the clouds at each of these shares of the shot. The
        //offsets are asked in this order, nearest to straight against the sun first
        private static readonly float[] ACACIA_SUN_ASIDE = { 0f, 10f, -10f, 20f, -20f };
        private static readonly float[] ACACIA_SUN_ASKED = { 0f, 0.5f, 1f };
        private const float ACACIA_SUN_SEEN = 0.5f;

        /// <summary>The acacia's shot, by the way it was flown, in the intro's log line.</summary>
        internal const string ACACIA = "the acacia", ACACIA_AGAINST_THE_SUN = "the acacia against the sun";

        //Every path keeps this much air off every solid, and off the ground.
        private const float MARGIN = 1.2f;
        private const float ABOVE_GROUND = 1.5f;

        private const int TRIES = 24;

        /// <summary>The prologue for the savanna on screen, or null when its planting is not built.</summary>
        /// <param name="endPosition">The pose the intro hands the camera back at (<see cref="IntroContext.GamePosition"/>),
        /// which the grass home lands on.</param>
        /// <param name="endTarget">What that pose looks at.</param>
        /// <param name="sun">Towards the sun (<see cref="IntroContext.SunDirection"/>), which the acacia's track is flown against
        /// (#1435).</param>
        /// <param name="sunSeen">What a lens will see of that sun (<see cref="IntroContext.SunSeen"/>), null where the tier or the
        /// device draws no shafts.</param>
        public static IntroShot[] Build(SceneRenderer scenes, Vector3 endPosition, Vector3 endTarget, float fieldOfView, Vector3? sun,
            Func<Vector3, float, float> sunSeen, Random random) =>
            Build(SavannaLand.Of(scenes), endPosition, endTarget, fieldOfView, random, sun, sunSeen);

        /// <summary>The prologue over <paramref name="land"/>, or null without one: the same, with no device (a test's).</summary>
        internal static IntroShot[] Build(SavannaLand land, Vector3 endPosition, Vector3 endTarget, float fieldOfView, Random random,
            Vector3? sun = null, Func<Vector3, float, float> sunSeen = null)
        {
            if (land == null) return null;

            //Every instance of every mesh planted, as the sphere round its mesh — NOT the spacing footprints,
            //which a bush's crown overhangs: held clear of those, the first cut's walk round the baobab
            //photographed as a frame of foliage at arm's length.
            var ground = new IntroGround(land.Height);
            foreach (PlantFigure solid in land.Solids) ground.Add(solid);

            //The plain: the bearing that puts one of the fires nearest the middle of the frame, a little to one
            //side of the line to the arena — the ring of fires is the one thing here that is also a light.
            IntroShot plain = ground.Establishing("the plain", PLAIN_FROM, PLAIN_TO, PLAIN_ABOVE_FROM, PLAIN_ABOVE_TO,
                PLAIN_SECONDS, fieldOfView * 1.1f, random, TRIES, MARGIN,
                score: bearing =>
                {
                    float nearest = MathF.PI;
                    foreach (Vector3 at in land.Fires)
                    {
                        float off = MathF.Abs(MathHelper.WrapAngle(MathF.Atan2(at.Z, at.X) - bearing - 0.2f));
                        nearest = MathF.Min(nearest, off);
                    }
                    return -nearest;
                });
            IntroShot baobab = Baobab(ground, land.Baobabs, fieldOfView, random);
            IntroShot acacia = Acacia(ground, land.Acacias, fieldOfView, sun, sunSeen, (plain?.Seconds ?? 0f) + (baobab?.Seconds ?? 0f), random);

            //Last the flight home, cut from whichever shot stands before it (#1108); off the same roll after the three, so they
            //are the shots they were
            IntroShot before = acacia ?? baobab ?? plain;
            (Vector3, Vector3)? cutFrom = null;
            if (before != null)
            {
                before.Pose(1f, out Vector3 lens, out Vector3 look);
                cutFrom = (lens, look);
            }

            IntroShot home = SavannaLanding.Build(land, endPosition, endTarget, fieldOfView, random, cutFrom);
            return IntroGround.Cut(plain, baobab, acacia, home);
        }

        /// <summary>A slow walk round a baobab, the lens on its crown.</summary>
        private static IntroShot Baobab(IntroGround ground, IReadOnlyList<PlantFigure> baobabs, float fieldOfView, Random random)
        {
            if (baobabs.Count == 0) return null;

            int first = random.Next(baobabs.Count);
            for (int n = 0; n < baobabs.Count; n++)
            {
                PlantFigure tree = baobabs[(first + n) % baobabs.Count];
                Vector2 centre = new(tree.Crown.X, tree.Crown.Z);
                float radius = tree.Reach + BAOBAB_AIR;
                Vector3 look = Vector3.Lerp(tree.Root, tree.Crown, 0.85f);

                for (int attempt = 0; attempt < TRIES; attempt++)
                {
                    float from = (float)random.NextDouble() * MathHelper.TwoPi;
                    float sign = random.Next(2) == 0 ? 1f : -1f;
                    Vector3[] path = ground.Arc(centre, radius, from, from + sign * BAOBAB_ARC_RADIANS,
                        BAOBAB_ABOVE_FROM, BAOBAB_ABOVE_TO, IntroGround.PATH_POINTS);

                    //The tree itself is the subject and is kept out by its own figure; the rest by the margin —
                    //and something must not stand between the lens and the tree the whole way round (#610): at one
                    //scene seed a bush did, and the shot was three seconds of foliage at arm's length. One stand of
                    //the five may be screened. Not asked of the acacia's track: in a grove every neighbour's flat
                    //crown is a sphere of its whole reach to this test, which hides everything, and the track
                    //never showed the fault.
                    if (!ground.Clear(path, MARGIN, ABOVE_GROUND)) continue;
                    if (!ground.SightClear(path, look, tree.Reach + 1f, allowedBlocked: 1)) continue;

                    return new IntroShot("the baobab", path, BAOBAB_SECONDS, fieldOfView * 1.15f, lookAt: look);
                }
            }

            return null;
        }

        /// <summary>
        /// A lateral track past an acacia in the thickest grove, the lens on its crown: against the sun where its shafts are drawn
        /// and <paramref name="sunSeen"/> says the disc stands clear of the clouds when the reel comes to it,
        /// <paramref name="startsAt"/> seconds in (#1435), from any side of the tree otherwise. ⚠ With no shafts, with a cloud
        /// before the sun, or with the sun over the frame, the side turned to the lens is only the tree's dark one.
        /// </summary>
        internal static IntroShot Acacia(IntroGround ground, IReadOnlyList<PlantFigure> acacias, float fieldOfView, Vector3? sun,
            Func<Vector3, float, float> sunSeen, float startsAt, Random random)
        {
            if (acacias.Count == 0) return null;

            //The acacias by how many others stand within a grove's reach of them, thickest first — a lone tree
            //is a tree, one in its grove is the savanna.
            var order = new List<(int Index, int Grove)>(acacias.Count);
            for (int i = 0; i < acacias.Count; i++)
            {
                int grove = 0;
                for (int j = 0; j < acacias.Count; j++)
                    if (j != i && Vector3.Distance(acacias[i].Root, acacias[j].Root) < GROVE_REACH) grove++;
                order.Add((i, grove));
            }
            order.Sort((a, b) => b.Grove.CompareTo(a.Grove));
            int tried = Math.Min(order.Count, 12);

            //The track from any side first, though the one against the sun may take its place: the roll is drawn the same whether
            //a cloud stands before the sun or not, and the flight home after it is rolled the same
            IntroShot any = null;
            for (int n = 0; n < tried && any == null; n++)
                for (int attempt = 0; attempt < 8 && any == null; attempt++)
                    any = AcaciaTrack(ground, acacias[order[n].Index], (float)random.NextDouble() * MathHelper.TwoPi, fieldOfView, ACACIA);

            if (sun is not { Y: > 0f } towards || sunSeen == null) return any;

            float farSide = MathF.Atan2(-towards.Z, -towards.X);
            for (int n = 0; n < tried; n++)
                foreach (float aside in ACACIA_SUN_ASIDE)
                {
                    IntroShot against = AcaciaTrack(ground, acacias[order[n].Index], farSide + MathHelper.ToRadians(aside),
                        fieldOfView, ACACIA_AGAINST_THE_SUN);
                    if (against != null && SunUnderTheTopEdge(against, towards) && SunStaysOut(against, sunSeen, startsAt)) return against;
                }

            return any;
        }

        /// <summary>The track past <paramref name="tree"/> with the lens on the side of it that <paramref name="bearing"/> points
        /// to, or null where something planted stands in it.</summary>
        private static IntroShot AcaciaTrack(IntroGround ground, in PlantFigure tree, float bearing, float fieldOfView, string name)
        {
            Vector2 away = IntroGround.Heading(bearing);
            Vector2 across = new(-away.Y, away.X);
            Vector2 middle = new Vector2(tree.Crown.X, tree.Crown.Z) + away * (tree.Reach + ACACIA_AIR);
            Vector3[] path = ground.Hug(middle - across * (ACACIA_TRACK * 0.5f), middle + across * (ACACIA_TRACK * 0.5f),
                ACACIA_ABOVE, ACACIA_ABOVE, IntroGround.PATH_POINTS);

            return ground.Clear(path, MARGIN, ABOVE_GROUND)
                ? new IntroShot(name, path, ACACIA_SECONDS, fieldOfView * 1.1f, lookAt: tree.Crown)
                : null;
        }

        //Whether the sun stands low enough for the shot's lens, halfway through it, to have it in the frame. A level file can put
        //the scene under another dome, whose sun may be 55 degrees up: against that one the shot is a tree's dark side
        private static bool SunUnderTheTopEdge(IntroShot shot, Vector3 towards)
        {
            shot.Pose(0.5f, out Vector3 lens, out Vector3 look);
            Vector3 seen = Vector3.TransformNormal(towards, Matrix.CreateLookAt(lens, look, Vector3.Up));
            return seen.Z < 0f && seen.Y < -seen.Z * MathF.Tan(shot.FieldOfView * 0.5f);
        }

        //Whether the clouds leave the sun out for a shot that begins startsAt seconds from now
        private static bool SunStaysOut(IntroShot shot, Func<Vector3, float, float> sunSeen, float startsAt)
        {
            foreach (float t in ACACIA_SUN_ASKED)
            {
                shot.Pose(t, out Vector3 lens, out _);
                if (sunSeen(lens, startsAt + t * shot.Seconds) < ACACIA_SUN_SEEN) return false;
            }

            return true;
        }
    }
}
