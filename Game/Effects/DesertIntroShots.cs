using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;

namespace BS3D.Effects
{
    /// <summary>
    /// The desert's own shots for a chapter intro's prologue (#559): the island in the erg from high over the
    /// dunes with the pyramids in the distance, the pyramids (#1068), a beetle walking low over the sand and digging back in
    /// (#1110), a low run downwind that climbs a dune's windward slope and crests it over the slip face — cut together, and last
    /// the scorpion home (<see cref="DesertLanding"/>, #1110): a close view of a scorpion coming up out of the sand and walking,
    /// that takes off from it and lands on the gameplay pose. Where no flight home is clear, the scorpion is a shot of its own and the reel
    /// cuts to the tour's last leg after it.
    /// <para>
    /// The owner (#1110): "give them more time in the intro", the critters. The two close shots are cued, not waited for: each
    /// cues the scene's featured beetle or scorpion (<see cref="SceneRenderer.CueDesertCritter"/>) and its look follows the
    /// creature where its life, a pure function of the clock, says it is (<see cref="SceneRenderer.DesertFeatureAt"/>). The time
    /// is found in the shots round them: the flock shot (2.9 s) is gone, and the crest is 0.6 s shorter at the pace it had.
    /// </para>
    /// <para>
    /// ⚠ <b>The creature is re-cued on every frame of its shot</b> (<see cref="IntroShot.Track"/>), its onset counted back from
    /// how far into the shot the intro's clock is: the scene draws it on the wall clock, which a pause does not stop and a
    /// hitch does not hold to a frame's worth (<c>ChapterIntro.MAX_INTRO_STEP</c>), and the look is laid on the shot's own
    /// seconds. Cued once, on the shot's first frame, a pause or a hitch left the creature ahead of its look for the rest of the
    /// shot, the look on sand it had left or the beetle gone under before the cut. A pause still lets it walk on under the
    /// menu; the shot's next frame puts it back.
    /// </para>
    /// <para>
    /// <b>The dunes are read off <see cref="TerrainMirror.Desert"/></b>, the CPU mirror of <c>Desert.fx</c>'s
    /// own height field, so the crest run knows where the crests are and the lens clears each one by a stated
    /// height (<see cref="AridIntroPaths.Hug"/>). The dunes are not seeded by <c>sceneseed=</c>, so every roll here
    /// chooses among the same land. Built once when the intro begins; nothing here runs per frame.
    /// </para>
    /// </summary>
    internal static class DesertIntroShots
    {
        //The erg: the establishing shot, a slow arc over the dunes on the far side of the arena from the pyramids, dollying in and
        //craning up, so that the island stands before them in its clearing and the scene is seen to have them before the closer
        //look comes (#1434, the owner: with none in sight "the next shot of them comes as a surprise"). The arc runs between
        //WIDE_OFF_FROM and WIDE_OFF_TO off the line from the pyramids through the arena, one way or the other, on either side of
        //it, so they stand beside the island and its cables rather than behind them. The look is past the island, this share of
        //the way on to the saddle between the two and level with the arena, which holds the island low on one side of the frame,
        //the pyramids on the other and the sun over them. The ground is cleared by at least WIDE_CLEARANCE wherever the arc
        //crosses a crest.
        private const float WIDE_FROM_RADIUS = 250f;
        private const float WIDE_TO_RADIUS = 210f;
        private const float WIDE_OFF_FROM = 0.26f, WIDE_OFF_TO = 0.52f, WIDE_OFF_JITTER = 0.03f;
        private const float WIDE_FROM_HEIGHT = 32f;
        private const float WIDE_TO_HEIGHT = 44f;
        private const float WIDE_LOOK_ON = 0.28f, WIDE_LOOK_Y = 0f;
        internal const float WIDE_CLEARANCE = 12f;
        private const float WIDE_SECONDS = 3.2f;

        //The crest: a run this long DOWNWIND — up a windward slope, over the knife edge, down the slip face — at
        //least this high over the highest sand at and beside the line, somewhere in the band of full dunes past the
        //clearing's ramp. Of CREST_CANDIDATES rolled runs the one with the most relief under it is taken, since a
        //run along an interdune flat is a shot of nothing. Pitched down a little so the sand is the frame.
        //
        //⚠ SLOW AND SMOOTH, NOT A ROLLER COASTER (#645). The first cut ran 95 units in 3.3 s (30 u/s) over a
        //five-point window: measured over sixteen rolls, the lens's vertical acceleration was 49 u/s² rms and up
        //to 450, and the view pitched 45 degrees a second rms and up to 159 — "jerky, and too fast, like a
        //roller coaster" in the owner's words. Now 61 units in 3.4 s (18 u/s), its height rounded like a drone's
        //flight (`AridIntroPaths.Hug`, #1109); 72 in 4.0 s until #1110 gave the critters the time.
        private const float CREST_RUN = 61f;
        internal const float CREST_CLEARANCE = 2.6f;
        private const float CREST_LATERAL = 2.5f;
        private const float CREST_INNER = 215f;
        private const float CREST_OUTER = 360f;
        private const int CREST_CANDIDATES = 48;
        private const float CREST_PITCH_DOWN_DEGREES = 7f;
        private const float CREST_PITCH_DAMPING = 0.6f;
        private const float CREST_SECONDS = 3.4f;

        //The scorpion (#966), where no scorpion home is clear: a low lens as far from the burrow and as high over the sand as
        //the scorpion home's close view stands (one copy of the figures, DesertLanding.STAND and LENS_ABOVE), the burrow
        //somewhere in the clearing at a radius between these, the lens easing in this much over the shot; the scorpion comes
        //up this long into it, walks across the frame with the look on it, and the shot holds it through its walk and
        //SCORPION_AFTER more (#1110: it cut away mid-step)
        internal const float SCORPION_STAND = DesertLanding.STAND, SCORPION_CLEARANCE = DesertLanding.LENS_ABOVE, SCORPION_PUSH = 0.7f;
        private const float SCORPION_INNER = 42f, SCORPION_OUTER = 70f;
        internal const float SCORPION_ONSET = 0.4f;
        private const float SCORPION_AFTER = 0.3f;
        internal static readonly float ScorpionSeconds = SCORPION_ONSET + SceneRenderer.DesertFeatureWalkEnds() + SCORPION_AFTER;

        //The beetle (#1110): the featured beetle cued so that it has come up and walked BEETLE_WALKED seconds by the shot's
        //first frame, its double line of prints behind it, then walks on, stops and digs back in nose first in a puff of sand,
        //the dig done as the shot cuts (SceneRenderer.DesertFeatureWalkEnds and DesertFeatureSeconds say when: its life ends on
        //the shot's last moment, which the re-cue every frame keeps it to, so neither it, its hole nor its prints go early).
        //Somewhere on the clearing's flat sand between BEETLE_INNER and BEETLE_OUTER, walking round the island; the lens on the
        //island's side of it, so it looks out at the dunes, BEETLE_SIDE off its line and BEETLE_AHEAD ahead along it,
        //BEETLE_LENS_ABOVE over the sand, dollying with its pace smoothed over BEETLE_SMOOTH either side; the look
        //BEETLE_LOOK_ABOVE over its foot, so it walks in the lower third with the far dunes along the top edge; BEETLE_LENS of
        //the game's lens. The lens looks down on it at about the twenty degrees the references do, so its trail lies open
        //behind it, and stands back far enough that the beetle as drawn, antennae and legs included, spans under a fifth of a
        //16:9 frame's width (#1158, the owner: "they are small beetles and the burrowing animation does not look very realistic,
        //so let it be seen less"; DesertIntroShotsTests holds it).
        internal const float BEETLE_SIDE = 3.5f, BEETLE_AHEAD = 0.8f, BEETLE_LENS_ABOVE = 1.23f, BEETLE_LOOK_ABOVE = 0.35f;
        private const float BEETLE_INNER = 40f, BEETLE_OUTER = 68f;
        internal const float BEETLE_WALKED = 1.2f, BEETLE_SECONDS = 3.6f, BEETLE_LENS = 0.7f;
        private const float BEETLE_SMOOTH = 0.6f;

        //How far off the arena's shade (InTheShade) a close shot's creature stands, and what throws it beside the island: the
        //cluster and the glass it hangs from, half as wide as the chapter's first level hangs them and as high as its glass
        internal const float SHADE_MARGIN = 1.5f;
        private const float HUNG_RADIUS = 8f, HUNG_TOP = 15f;

        //The pyramids (#1068, the owner: "the shot of the pyramids is missing"), flown so that the sun's shafts stand out in it and
        //both great pyramids are seen whole with air round them (#1434, the owner): a slow push low over the dunes towards the
        //sun, the disc cut the whole way by the shoulder Khafre turns to Khufu, so its light comes down that edge, through the
        //saddle between the two and over the dark side of the dune in front. The disc stands this share of Khafre's height up
        //the edge at the start and at the end, which is what says how far off the lens flies: some 590 and 570 units from it
        //under the desert's sun. ⚠ That is as far as the disc can be cut at all: it is off the tip from much farther, and nearer
        //Khufu stands beside the lens and is cut off by the frame. So the distance the eye wants beyond it is the lens's:
        //PYRAMIDS_LENS times the game's. ⚠ Not at the tip: with light down both its edges the pyramid reads as made of light. A
        //roll sets the disc up to PYRAMIDS_NUDGE to either side of the edge at the start, a small part of its own radius there,
        //easing onto it. The look is between the two: this share of the way from Khufu to Khafre and this share up Khufu's
        //height. The arena stays behind the lens the whole run.
        internal const float PYRAMIDS_SHOULDER_FROM = 0.94f, PYRAMIDS_SHOULDER_TO = 0.905f;
        private const float PYRAMIDS_NUDGE = 2f;
        internal const float PYRAMIDS_CLEARANCE = 7f;
        private const float PYRAMIDS_LENS = 1.5f;
        private const float PYRAMIDS_LOOK_ACROSS = 0.27f, PYRAMIDS_LOOK_FRACTION = 0.38f;
        private const float PYRAMIDS_SECONDS = 4.2f;

        /// <summary>The prologue for the desert being drawn, or null when there is no desert config.</summary>
        /// <param name="clock">The game's wall clock, which the scene draws the beetle and the scorpion on and their onsets are
        /// counted from (<see cref="IntroContext.Clock"/>).</param>
        /// <param name="endPosition">The pose the intro hands the camera back at (<see cref="IntroContext.GamePosition"/>),
        /// which the scorpion home lands on.</param>
        /// <param name="endTarget">What that pose looks at.</param>
        /// <param name="sun">Towards the sun (<see cref="IntroContext.SunDirection"/>), whose shade off the arena the two close
        /// shots keep their creatures out of (<see cref="InTheShade"/>); null where there is no rig.</param>
        public static IntroShot[] Build(SceneRenderer scenes, Func<float> clock, Vector3 endPosition, Vector3 endTarget, float fieldOfView,
            Vector3? sun, Random random)
        {
            if (scenes?.GetSceneConfig(SceneKind.Desert) is not DesertSceneConfig desert) return null;
            return Build(desert, (at, yaw, onset, scorpion) => scenes.CueDesertCritter(at, yaw, (clock?.Invoke() ?? 0f) + onset, scorpion),
                endPosition, endTarget, fieldOfView, sun, random);
        }

        /// <summary>
        /// The prologue off a config, with no renderer: what the tests fly. <paramref name="cue"/> cues the featured beetle or
        /// scorpion (where it comes up, its heading, its onset in seconds from the moment of the call, and whether it is the
        /// scorpion), on every frame of its shot (see the class's note), null for none. The erg, the pyramids, the beetle, the
        /// crest and the scorpion home where one is clear (#1110), which lands on the pose; where none is, the scorpion as a shot
        /// of its own last, and the tour's arrival leg after it.
        /// </summary>
        internal static IntroShot[] Build(DesertSceneConfig desert, Action<Vector2, float, float, bool> cue, Vector3 endPosition,
            Vector3 endTarget, float fieldOfView, Vector3? sun, Random random)
        {
            float Ground(float x, float z) => TerrainMirror.Desert(x, z, desert);

            //The erg, the pyramids, the scorpion and the crest rolled in the order they always were, the beetle's and the
            //landing's rolls after them
            IntroShot erg = Erg(desert, Ground, fieldOfView, random);
            IntroShot pyramids = PyramidsShot(desert, Ground, fieldOfView, sun, random);
            IntroShot scorpion = Scorpion(cue, desert, Ground, fieldOfView, sun, random);
            IntroShot crest = Crest(desert, Ground, fieldOfView, random);
            IntroShot beetle = Beetle(cue, desert, Ground, fieldOfView, sun, random);
            IntroShot home = DesertLanding.Build(desert, cue == null ? null : (at, yaw, onset) => cue(at, yaw, onset, true),
                endPosition, endTarget, fieldOfView, sun, random, out _);

            //The two close shots apart, the crest between them: two low shots over the sand in a row read as one
            var shots = new System.Collections.Generic.List<IntroShot> { erg };
            if (pyramids != null) shots.Add(pyramids);
            shots.Add(beetle);
            shots.Add(crest);
            shots.Add(home ?? scorpion);
            return shots.ToArray();
        }

        /// <summary>
        /// Whether <paramref name="at"/> on the clearing's sand lies in the arena's shade, or within a creature's reach of it: the
        /// island's, the disc of its top carried along the ground as far as this sun throws its height, and that of the cluster and
        /// the glass over it, a lane as wide as they are and longer than the clearing. The desert's sun is low (#1434) and lays both
        /// over the sand on the side of the opening pose, and a scorpion or a beetle there is a dull shape on dull sand: every
        /// close shot stands in the sun. False with no sun.
        /// </summary>
        internal static bool InTheShade(Vector2 at, Vector3? sun, DesertSceneConfig desert, float margin = SHADE_MARGIN) =>
            InTheShadeOf(ArenaIsland.RADIUS, ArenaIsland.TOP_Y, at, sun, desert, margin) || InTheShadeOf(HUNG_RADIUS, HUNG_TOP, at, sun, desert, margin);

        //Of a round thing of this radius on the arena's axis with its top this high
        private static bool InTheShadeOf(float radius, float top, Vector2 at, Vector3? sun, DesertSceneConfig desert, float margin)
        {
            if (sun is not { Y: > 0f } towards) return false;

            Vector2 thrown = new Vector2(-towards.X, -towards.Z) * ((top - desert.LevelY) / towards.Y);
            float along = MathHelper.Clamp(Vector2.Dot(at, thrown) / MathF.Max(thrown.LengthSquared(), 1e-6f), 0f, 1f);
            return Vector2.Distance(at, thrown * along) < radius + margin;
        }

        /// <summary>
        /// A shot whose lens and look are given on its own seconds (<paramref name="lens"/> and <paramref name="look"/> at each
        /// second of it), as its creature's life is, <paramref name="onFrame"/> keeping the creature on them: the points are laid
        /// where the shot's eased clock shows them (<see cref="IntroShot.Uneased"/>), so the look is on the creature at every frame.
        /// </summary>
        private static IntroShot OnTheClock(string name, Func<float, Vector3> lens, Func<float, Vector3> look, float seconds,
            float fieldOfView, Action<float> onFrame)
        {
            var path = new Vector3[AridIntroPaths.POINTS];
            var looks = new Vector3[AridIntroPaths.POINTS];
            for (int k = 0; k < path.Length; k++)
            {
                float shown = IntroShot.Uneased(k / (float)(path.Length - 1)) * seconds;
                path[k] = lens(shown);
                looks[k] = look(shown);
            }

            return new IntroShot(name, path, seconds, fieldOfView, lookAtPath: looks, onFrame: onFrame);
        }

        /// <summary>
        /// A darkling beetle low over the sand (#1110, the owner's "give them more time in the intro"): the featured beetle cued
        /// to be walking already on the shot's first frame (<see cref="BEETLE_WALKED"/>), its trail of prints behind it, the lens
        /// beside it dollying with its pace, the look on it; it stops and digs back in nose first, the dig done as the shot cuts.
        /// </summary>
        internal static IntroShot Beetle(Action<Vector2, float, float, bool> cue, DesertSceneConfig desert, Func<float, float, float> ground,
            float fieldOfView, Vector3? sun, Random random)
        {
            Vector2 outward = AridIntroPaths.Bearing(AridIntroPaths.Roll(random, 0f, MathHelper.TwoPi));
            float radius = AridIntroPaths.Roll(random, BEETLE_INNER, BEETLE_OUTER);
            //In the arena's shade, the same place straight across it, which is in the sun
            if (InTheShade(outward * radius, sun, desert)) outward = -outward;
            Vector2 middle = outward * radius;
            Vector2 heading = new Vector2(-outward.Y, outward.X) * (random.Next(2) == 0 ? 1f : -1f);
            float yaw = MathF.Atan2(heading.X, heading.Y);

            //Where it comes up: the shot's half of its walk centred on the middle
            float onset = -(SceneRenderer.DESERT_FEATURE_EMERGE_SECONDS + BEETLE_WALKED);
            float Along(float seconds) =>
                Vector2.Distance(Flat(SceneRenderer.DesertFeatureAt(Vector2.Zero, yaw, seconds - onset, desert, scorpion: false)), Vector2.Zero);
            Vector2 start = middle - heading * (0.5f * (Along(0f) + Along(BEETLE_SECONDS)));

            Vector3 Foot(float seconds) => SceneRenderer.DesertFeatureAt(start, yaw, seconds - onset, desert, scorpion: false);

            //The lens's way along its line: its pace averaged over BEETLE_SMOOTH either side, so the lens rides through its
            //stops and starts and slows to rest as it stops
            float Smoothed(float seconds)
            {
                const int TAPS = 12;
                float sum = 0f;
                for (int k = 0; k <= TAPS; k++) sum += Along(seconds + BEETLE_SMOOTH * (2f * k / TAPS - 1f));
                return sum / (TAPS + 1);
            }

            Vector3 Lens(float seconds)
            {
                Vector2 at = start + heading * (Smoothed(seconds) + BEETLE_AHEAD) - outward * BEETLE_SIDE;
                return new Vector3(at.X, ground(at.X, at.Y) + BEETLE_LENS_ABOVE, at.Y);
            }

            return OnTheClock("the beetle", Lens, seconds => Foot(seconds) + Vector3.Up * BEETLE_LOOK_ABOVE, BEETLE_SECONDS,
                fieldOfView * BEETLE_LENS, cue == null ? null : seconds => cue(start, yaw, onset - seconds, false));
        }

        /// <summary>
        /// The Giza group from the sand (#1068), against the sun (#1434): low over the dunes, both great pyramids whole, the disc on
        /// the shoulder Khafre turns to Khufu, so the shafts come through the saddle between them. Null with no sun, or one too high
        /// or too low to stand behind that shoulder from the sand between here and the arena.
        /// </summary>
        internal static IntroShot PyramidsShot(DesertSceneConfig desert, Func<float, float, float> ground, float fieldOfView, Vector3? sun,
            Random random)
        {
            //Rolled first, so a seed flies the other shots it always did whatever comes of this one
            float nudge = (random.Next(2) == 0 ? 1f : -1f) * AridIntroPaths.Roll(random, 0f, PYRAMIDS_NUDGE);

            var placement = TerrainMirror.DesertPyramids(desert);
            if (placement.Count < 2 || sun is not { Y: > 0f } towards) return null;

            Vector3 khufu = placement[0].Centre, khafre = placement[1].Centre;
            var level = new Vector2(towards.X, towards.Z);
            float rise = towards.Y / level.Length();
            Vector2 back = -Vector2.Normalize(level), across = new(-back.Y, back.X);
            var foot = new Vector2(khafre.X, khafre.Z);
            if (Vector2.Dot(across, new Vector2(khufu.X, khufu.Z) - foot) < 0f) across = -across;

            //Seen corner on, as the group is turned (Pyramids.PlanTurn), Khafre is half its diagonal wide either side of the tip
            float halfWidth = placement[1].Side * 0.70710678f, height = placement[1].Height;

            //Where the lens stands for the disc to be `share` up the shoulder, from its own height: laid over flat sand first and
            //twice more over the heights it is flown at
            var plan = new Vector2[AridIntroPaths.POINTS];
            var path = new Vector3[plan.Length];
            for (int i = 0; i < plan.Length; i++) path[i].Y = desert.LevelY + PYRAMIDS_CLEARANCE;
            for (int pass = 0; pass < 3; pass++)
            {
                for (int i = 0; i < plan.Length; i++)
                {
                    float s = i / (float)(plan.Length - 1), share = MathHelper.Lerp(PYRAMIDS_SHOULDER_FROM, PYRAMIDS_SHOULDER_TO, s);
                    float away = (khafre.Y + share * height - path[i].Y) / rise;
                    plan[i] = foot + back * away + across * (halfWidth * (1f - share) + nudge * (1f - s));
                }
                plan = AridIntroPaths.Even(plan);
                path = AridIntroPaths.Hug(plan, ground, PYRAMIDS_CLEARANCE, 3f, PYRAMIDS_SECONDS);
            }

            //Past the clearing and short of the group's own feet, or there is no such shot under this sun
            Vector2 last = plan[^1], first = plan[0];
            if (first.Length() < desert.ClearingRadius || Vector2.Distance(last, foot) < placement[1].Side || Vector2.Dot(first, back) > 0f)
                return null;

            Vector3 between = Vector3.Lerp(khufu, khafre, PYRAMIDS_LOOK_ACROSS);
            var lookAt = new Vector3(between.X, khufu.Y + placement[0].Height * PYRAMIDS_LOOK_FRACTION, between.Z);
            return new IntroShot("the pyramids", path, PYRAMIDS_SECONDS, fieldOfView * PYRAMIDS_LENS, lookAt: lookAt);
        }

        /// <summary>
        /// A scorpion coming up out of the sand (#966, the owner's "players must feel: wow"): the lens low on the sand a few
        /// lengths off a burrow in the clearing, easing in, and the scorpion cued to come up nose first in a puff of sand the
        /// moment the shot is on screen (<see cref="SceneRenderer.CueDesertCritter"/>), then to walk across the frame, the look
        /// following it through its walk (#1110). Since #1110 only where no scorpion home is clear: that one opens on the same
        /// close view and takes off from it.
        /// </summary>
        internal static IntroShot Scorpion(Action<Vector2, float, float, bool> cue, DesertSceneConfig desert, Func<float, float, float> ground,
            float fieldOfView, Vector3? sun, Random random)
        {
            float bearing = AridIntroPaths.Roll(random, 0f, MathHelper.TwoPi);
            Vector2 burrow = AridIntroPaths.Bearing(bearing) * AridIntroPaths.Roll(random, SCORPION_INNER, SCORPION_OUTER);
            //In the arena's shade, straight across it, as the beetle
            if (InTheShade(burrow, sun, desert)) burrow = -burrow;
            float view = AridIntroPaths.Roll(random, 0f, MathHelper.TwoPi);
            Vector2 back = AridIntroPaths.Bearing(view);
            Vector2 from = burrow + back * SCORPION_STAND, to = burrow + back * (SCORPION_STAND - SCORPION_PUSH);
            //Across the frame: square to the lens's line, to one side or the other. Yaw runs from +Z towards +X
            Vector2 across = new Vector2(-back.Y, back.X) * (random.Next(2) == 0 ? 1f : -1f);
            float yaw = MathF.Atan2(across.X, across.Y);
            //The burrow a little back from the middle of the frame, so the walk crosses it
            Vector2 start = burrow - across * 0.6f;
            float seconds = ScorpionSeconds;

            Vector3 Lens(float shown)
            {
                float s = shown / seconds;
                Vector2 at = Vector2.Lerp(from, to, s);
                return new Vector3(at.X, ground(at.X, at.Y) + SCORPION_CLEARANCE * (1f - 0.1f * s), at.Y);
            }

            return OnTheClock("the scorpion", Lens, shown => ScorpionAt(start, yaw, shown, desert), seconds, fieldOfView * 0.75f,
                cue == null ? null : seconds => cue(start, yaw, SCORPION_ONSET - seconds, true));
        }

        /// <summary>Where the look holds the scorpion cued at <paramref name="start"/> along <paramref name="yaw"/>,
        /// <paramref name="shown"/> seconds into its shot: over its foot, at its burrow before it comes up.</summary>
        internal static Vector3 ScorpionAt(Vector2 start, float yaw, float shown, DesertSceneConfig desert) =>
            SceneRenderer.DesertFeatureAt(start, yaw, shown - SCORPION_ONSET, desert) + Vector3.Up * DesertLanding.LOOK_ABOVE;

        /// <summary>The establishing view: over the dunes, the island standing in its clearing and the pyramids in the distance
        /// beyond it (<see cref="WIDE_OFF_FROM"/>).</summary>
        internal static IntroShot Erg(DesertSceneConfig desert, Func<float, float, float> ground, float fieldOfView, Random random)
        {
            //Two rolls: which side of the line the arc runs on with a little of where along it, and which way it goes
            float roll = AridIntroPaths.Roll(random, -1f, 1f);
            bool outwards = random.Next(2) == 0;

            var placement = TerrainMirror.DesertPyramids(desert);
            Vector3 saddle = Vector3.Lerp(placement[0].Centre, placement[1].Centre, 0.5f);
            float line = MathF.Atan2(-saddle.Z, -saddle.X), side = roll < 0f ? -1f : 1f, jitter = (MathF.Abs(roll) * 2f - 1f) * WIDE_OFF_JITTER;
            float near = line + side * (WIDE_OFF_FROM + jitter), far = line + side * (WIDE_OFF_TO + jitter);
            Vector2[] plan = AridIntroPaths.Arc(Vector2.Zero, outwards ? near : far, outwards ? far : near, WIDE_FROM_RADIUS, WIDE_TO_RADIUS);

            //The crane is the designed height, its foot and top flown as laid and its smoothstep rounded
            //(AridIntroPaths.Hug); the dunes can only lift it.
            float level = ground(0f, 0f);
            Vector3[] path = AridIntroPaths.Hug(plan, ground, WIDE_CLEARANCE, 4f, WIDE_SECONDS,
                i => level + Crane(i, plan.Length, WIDE_FROM_HEIGHT, WIDE_TO_HEIGHT));

            return new IntroShot("the erg", path, WIDE_SECONDS, fieldOfView * 1.1f,
                lookAt: new Vector3(saddle.X * WIDE_LOOK_ON, WIDE_LOOK_Y, saddle.Z * WIDE_LOOK_ON));
        }

        /// <summary>
        /// Low and downwind over the dunes: the lens climbs a windward slope and tips over the crest, so the next
        /// dune's slip face opens under it. Of a few dozen runs rolled in the band of full dunes, the one with the
        /// most relief under it.
        /// </summary>
        internal static IntroShot Crest(DesertSceneConfig desert, Func<float, float, float> ground, float fieldOfView, Random random)
        {
            Vector2 wind = TerrainMirror.DesertWind(desert);

            float bestRelief = -1f;
            Vector2 bestFrom = Vector2.Zero, bestTo = Vector2.Zero;

            for (int attempt = 0; attempt < CREST_CANDIDATES; attempt++)
            {
                float bearing = AridIntroPaths.Roll(random, 0f, MathHelper.TwoPi);
                Vector2 middle = AridIntroPaths.Bearing(bearing) * AridIntroPaths.Roll(random, CREST_INNER + CREST_RUN * 0.5f, CREST_OUTER - CREST_RUN * 0.5f);
                Vector2 from = middle - wind * (CREST_RUN * 0.5f);
                Vector2 to = middle + wind * (CREST_RUN * 0.5f);

                //Both ends in the band, so the run never drops into the clearing's ramp.
                if (from.Length() < CREST_INNER || to.Length() < CREST_INNER) continue;

                float low = float.MaxValue, high = float.MinValue;
                for (int k = 0; k <= 16; k++)
                {
                    Vector2 at = Vector2.Lerp(from, to, k / 16f);
                    float h = ground(at.X, at.Y);
                    low = MathF.Min(low, h);
                    high = MathF.Max(high, h);
                }

                if (high - low <= bestRelief) continue;

                bestRelief = high - low;
                bestFrom = from;
                bestTo = to;
            }

            //Every candidate refused only if the band is thinner than the run, which the shipped config is not;
            //then the run goes straight downwind through the band's middle.
            if (bestRelief < 0f)
            {
                Vector2 across = new(-wind.Y, wind.X);
                bestFrom = across * ((CREST_INNER + CREST_OUTER) * 0.5f) - wind * (CREST_RUN * 0.5f);
                bestTo = bestFrom + wind * CREST_RUN;
            }

            Vector3[] path = AridIntroPaths.Hug(AridIntroPaths.Line(bestFrom, bestTo), ground, CREST_CLEARANCE, CREST_LATERAL, CREST_SECONDS);

            return new IntroShot("the crest", path, CREST_SECONDS, fieldOfView * 1.15f,
                lookAhead: 16f, pitchDownDegrees: CREST_PITCH_DOWN_DEGREES, pitchDamping: CREST_PITCH_DAMPING);
        }

        private static Vector2 Flat(Vector3 v) => new(v.X, v.Z);

        //A crane's height at point i: smoothstepped between the two.
        private static float Crane(int i, int count, float from, float to)
        {
            float s = i / (float)(count - 1);
            return MathHelper.Lerp(from, to, s * s * (3f - 2f * s));
        }
    }
}
