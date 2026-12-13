using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;

namespace BS3D.Effects
{
    /// <summary>
    /// The camera's answer to losing on the line (#434): the moment the cluster crosses the floor's net, the
    /// lens is taken off the player and flown in at the crossing point, and the result screen is held back for
    /// a beat so the moment can register.
    /// <para>
    /// <b>It is the loss-side counterpart of <see cref="DropCinematic"/></b> and is built the same way — a pose
    /// and a blend, not a mode. The camera path composes it exactly as it composes that one, and
    /// <c>CameraTakeoverEngaged</c> counts it, so the gun stops answering and the aim stops being read for the
    /// same reason and through the same gate.
    /// </para>
    /// <para>
    /// <b>Why the ending waits.</b> Until #434 a line loss went straight from the frame a ball crossed to the
    /// result page — the owner's report is that there was no way to see what had happened or why. The hold is
    /// the whole point of the feature and not a delay bolted to it: the net is flaring, the camera is arriving,
    /// and a player who has just lost gets a moment to watch it rather than a page of numbers.
    /// </para>
    /// <para>
    /// <b>And the world slows while it waits</b> (#1330, the owner: a car crash seen through adrenaline, "time for a
    /// short moment of sadness, a breath, and then Retry"). The one exception to the game's real time (#1046): the drop
    /// cinematic and the Cut still run at 1. This class owns the loss's clock — the world's pace eases from 1 down to
    /// <see cref="SLOW_PACE"/> over <see cref="EASE_DOWN"/>, holds there for <see cref="HoldSeconds"/> and eases back up
    /// over <see cref="EASE_UP"/>, the page going up as it reaches 1 — and the session feeds everything the loss shows
    /// <see cref="Slowed"/> seconds: the simulation, the net, the sparks, a blast in flight, the lens's own move. The
    /// pace is a function of the wall seconds since the crossing and <see cref="WorldAt"/> its integral in closed form,
    /// so how much of the world a frame lives does not depend on how the beat was cut into frames.
    /// </para>
    /// <para>
    /// <b>Skippable after <see cref="SKIP_AFTER"/></b> (the owner, 2026-12-07): the crash itself is never cut short, and a
    /// player on their tenth retry of a hard level need not sit through the rest. A skip puts the page up at once and the
    /// world back to 1. No hint says so, as over a cleared level's drop: the moment is for the loss, not for a prompt.
    /// </para>
    /// </summary>
    internal sealed class LineLossCinematic
    {
        //The world's pace through the beat, in wall seconds: down quickly, so the crash is felt at full speed and time then
        //stretches; held; and back up as the page arrives, so the world under the page runs at 1 and does not jump to it
        private const float EASE_DOWN = 0.4f;
        private const float SLOW_HOLD = 2.3f;
        private const float EASE_UP = 0.5f;

        /// <summary>The world's pace at its slowest: a little under a third, slow enough to read as time stretching and
        /// fast enough that the swing into the net is still seen to move.</summary>
        internal const float SLOW_PACE = 0.3f;

        /// <summary>Wall seconds into the beat before a press may skip it.</summary>
        internal const float SKIP_AFTER = 1.0f;

        //The lens's fly-in, in the WORLD's seconds: it crawls in with everything else. Then it holds at the crossing point
        //with the net at full flare until the page takes the camera from there, so nothing is spent flying back out.
        private const float MOVE_IN = 0.55f;

        //How close the lens comes to the crossing point, and how far round the arena it stands to get there.
        //Near enough that the beam and the ball that crossed it are both large in frame; not so near that the
        //cluster above fills it, because what is being explained is the LINE and not the cluster. The nearest it
        //comes: a cluster hanging deep through the net puts it further back, until both ends fit (FRAME_MARGIN).
        private const float STAND_OFF = 13f;

        //And how far above the net the lens rides. Slightly over it, looking very slightly down: a lens under
        //the line would frame the crossing against the drain's dark throat, where a red beam reads as nothing.
        //Over the net, not over the lowest ball (#1354): since the rescue window (#1334) a loss can be taken with the
        //cluster hanging many units through the net, and a lens risen over that ball stood under the net, in the
        //funnel or outside it, with the line that lost the level out of the picture.
        private const float RISE = 3.2f;

        //The angle kept clear between either end of what is framed (the net where the cluster goes through it, and the
        //lowest ball) and the frame's top or bottom edge, in radians: the lens stands back until both fit with this to
        //spare (#1354). About four degrees of the tightened lens's twenty-odd either side of its middle.
        internal const float FRAME_MARGIN = 0.07f;

        //How much further back each try stands when the two ends do not fit yet, and how many tries at most: the
        //farthest stand (LENS_REACH) is reached well inside them
        private const float STAND_OFF_GROWTH = 1.08f;
        private const int STAND_OFF_TRIES = 40;

        //And the farthest from the arena's centre the lens stands back to: over the island's own stone, inside the hole the
        //scenes cut their ground round it, so no scene's hills or walls stand between the lens and the net (#1354). A
        //cluster hanging deeper than both ends fit from here keeps the net in the frame and lets the lowest ball go.
        internal const float LENS_REACH = ArenaIsland.TERRAIN_HOLE_RADIUS;

        //Under the glass ceiling (#1327), as the drop cinematic is: a plate pressed down onto a flat cluster can hang lower
        //than RISE over the line, and the lens then stands GLASS_CLEARANCE under its underside, though never less than
        //MIN_RISE over the crossing, which still looks down across the beam.
        private const float GLASS_CLEARANCE = 1.5f;
        private const float MIN_RISE = 0.8f;

        //The blend in and out of the player's own pose, both eased. The out is longer than the in: arriving has
        //to be quick to feel immediate, and leaving is the result page's own arrival, which must not snatch. The in
        //is in the world's seconds like the move, the out in the wall's (the world is back at 1 by then).
        private const float BLEND_IN = 0.30f;
        private const float BLEND_OUT = 0.45f;

        //A touch tighter than the play camera, which is what makes the arrival read as leaning IN rather than
        //as sliding sideways.
        private const float FIELD_OF_VIEW_SCALE = 0.86f;

        private bool _running;
        private bool _skipped;
        private float _age;
        private float _playerFov;
        private Vector3 _from;
        private Vector3 _aim;
        private Vector3 _to;

        /// <summary>Whether the camera is being taken, or is still on its way back to the player's pose.</summary>
        public bool Engaged => _running || _blend > 0f;

        /// <summary>How much of this pose is mixed into the player's, 0…1.</summary>
        public float Blend => _blend;
        private float _blend;

        public Vector3 Position { get; private set; }
        public Vector3 Target { get; private set; }
        public float FieldOfView { get; private set; }

        /// <summary>
        /// How long the world holds at its slowest before it eases back and the page goes up: <see cref="SLOW_HOLD"/>,
        /// unless a run that films asked for longer with <c>linelosshold=</c> (#1178). The result page comes up when the beat
        /// ends, so a clip that wants the cut's detail a little longer has nothing but the page to film without it.
        /// </summary>
        public float HoldSeconds { get; set; } = SLOW_HOLD;

        /// <summary>The beat's whole length in wall seconds, from the crossing to the page.</summary>
        public float BeatSeconds => EASE_DOWN + HoldSeconds + EASE_UP;

        /// <summary>Whether the ending it is holding back may now be shown: the beat is over, or was skipped.</summary>
        public bool HoldExpired => _skipped || _age >= BeatSeconds;

        /// <summary>Wall seconds since the crossing.</summary>
        public float Age => _age;

        /// <summary>
        /// How deep into the slow the world is, 0 (real time) to 1 (<see cref="SLOW_PACE"/>): what the sound's drop follows,
        /// so the cut and the theme are dragged down exactly as far as the world is. 0 once the beat is over or skipped.
        /// </summary>
        public float Depth => _running && !_skipped ? (1f - PaceAt(_age)) / (1f - SLOW_PACE) : 0f;

        /// <summary>
        /// Takes the camera towards where the cluster went through the line: <b>the net is always in the frame</b>, at
        /// <paramref name="netCrossing"/>, and so is <paramref name="lowest"/>, the cluster's lowest ball (#1354, the owner:
        /// it may look at the lowest part, "but the red line must be in the picture: that is why the player lost").
        /// <para>
        /// The lens rides <see cref="RISE"/> over the higher of the two, which is the net whenever the cluster hangs through
        /// it, and stands outward from them at <see cref="STAND_OFF"/>, further back as far as it takes both ends to fit
        /// the tightened lens with <see cref="FRAME_MARGIN"/> to spare, but never past <see cref="LENS_REACH"/> from the
        /// arena's centre. It looks along the bisector of the two, so the net and the lowest ball sit evenly about the
        /// frame's middle; a cluster too deep for both from there keeps the net at the frame's top and the lowest ball goes
        /// out of its foot. On a shallow crossing the two are one point and this is the pose it always was.
        /// </para>
        /// </summary>
        /// <param name="netCrossing">Where the cluster goes through the net: on the net's plane, under the balls cutting it.</param>
        /// <param name="lowest">The cluster's lowest ball at the verdict, as deep under the net as it hangs.</param>
        /// <param name="playerEye">Where the lens is now, which is what it flies from and blends out of.</param>
        /// <param name="arenaCentre">The arena's own centre, which decides which side the lens comes in on:
        /// <b>outside</b> the crossing point rather than between it and the middle, so the shot looks inward
        /// across the beam and the island's rim is behind it instead of the open sky.</param>
        /// <param name="playerFov">The field of view being used now, so the tightening is relative.</param>
        /// <param name="glassUnderside">The ceiling plate's lower face (#1327); <see cref="float.PositiveInfinity"/> for none.</param>
        public void Begin(Vector3 netCrossing, Vector3 lowest, Vector3 playerEye, Vector3 arenaCentre, float playerFov,
            float glassUnderside)
        {
            _running = true;
            _skipped = false;
            _age = 0f;
            _blend = 0f;
            _playerFov = playerFov;
            _from = playerEye;

            //The middle of what is framed, in plan: where the stand is measured outward from
            Vector3 middle = Vector3.Lerp(netCrossing, lowest, 0.5f);

            //Outward from the centre, flattened: a stand computed in three dimensions would put the lens under
            //the island whenever the crossing point was low, which is most of the time — the line IS low.
            Vector3 outward = new(middle.X - arenaCentre.X, 0f, middle.Z - arenaCentre.Z);

            //A crossing dead over the middle has no outward direction of its own; the lens then comes from
            //where the player already was, which keeps the move short and never degenerates.
            if (outward.LengthSquared() < 0.01f)
            {
                outward = new Vector3(playerEye.X - arenaCentre.X, 0f, playerEye.Z - arenaCentre.Z);
                if (outward.LengthSquared() < 0.01f) outward = Vector3.UnitZ;
            }

            outward.Normalize();

            //Over the net while the cluster hangs through it, and under the glass (#1327)
            float over = MathF.Max(netCrossing.Y, lowest.Y);
            float height = over + MathF.Max(MIN_RISE, MathF.Min(RISE, glassUnderside - GLASS_CLEARANCE - over));

            //Back until both ends fit the tightened lens (the angle between them, halved, and the margin inside its half),
            //and never further than over the island's stone
            float half = playerFov * FIELD_OF_VIEW_SCALE * 0.5f;
            float limit = MathF.Max(STAND_OFF, LENS_REACH - new Vector2(middle.X - arenaCentre.X, middle.Z - arenaCentre.Z).Length());
            float standOff = STAND_OFF;
            bool fits = false;
            for (int i = 0; i < STAND_OFF_TRIES; i++)
            {
                _to = Stand(middle, outward, standOff, height);
                fits = Spread(_to, netCrossing, lowest) * 0.5f + FRAME_MARGIN <= half;
                if (fits || standOff >= limit) break;
                standOff = MathF.Min(standOff * STAND_OFF_GROWTH, limit);
            }

            //Along the bisector of the two directions, so neither end is nearer its edge than the other; and when the two do
            //not fit, the net is what stays: the frame's top edge at the margin over it, the lowest ball as far down as it goes
            Vector3 toNet = SafeNormal(netCrossing - _to), toLowest = SafeNormal(lowest - _to);
            float spread = Spread(_to, netCrossing, lowest);
            Vector3 along = fits || spread < 1e-4f
                ? SafeNormal(toNet + toLowest)
                : Slerp(toNet, toLowest, (half - FRAME_MARGIN) / spread, spread);
            _aim = along.LengthSquared() > 1e-6f ? _to + along * (middle - _to).Length() : middle;
        }

        //The unit direction a fraction t of the way round from a to b, which are theta apart
        private static Vector3 Slerp(Vector3 a, Vector3 b, float t, float theta)
        {
            float sine = MathF.Sin(theta);
            return (MathF.Sin((1f - t) * theta) * a + MathF.Sin(t * theta) * b) / sine;
        }

        private static Vector3 Stand(Vector3 middle, Vector3 outward, float standOff, float height)
        {
            Vector3 stand = middle + outward * standOff;
            stand.Y = height;
            return stand;
        }

        //The angle at the lens between the two ends of what is framed
        private static float Spread(Vector3 lens, Vector3 a, Vector3 b)
        {
            float cosine = Vector3.Dot(SafeNormal(a - lens), SafeNormal(b - lens));
            return MathF.Acos(Math.Clamp(cosine, -1f, 1f));
        }

        private static Vector3 SafeNormal(Vector3 v) => v.LengthSquared() > 1e-8f ? Vector3.Normalize(v) : Vector3.Zero;

        /// <summary>Steps the beat by a frame's <b>wall</b> seconds; the lens moves by the world's share of them.</summary>
        public void Update(float elapsed)
        {
            if (_running)
            {
                float lived = WorldAt(_age + elapsed) - WorldAt(_age);
                _age += elapsed;

                //Eased all the way in, so the arrival has no corner in it: the lens leaves the player at rest
                //and settles at the crossing point at rest, and everything between is one move.
                float t = MathHelper.Clamp(WorldAt(_age) / MOVE_IN, 0f, 1f);
                float eased = MathHelper.SmoothStep(0f, 1f, t);

                Position = Vector3.Lerp(_from, _to, eased);
                Target = _aim;
                FieldOfView = MathHelper.Lerp(_playerFov, _playerFov * FIELD_OF_VIEW_SCALE, eased);

                _blend = MathF.Min(1f, _blend + lived / BLEND_IN);
            }
            else if (_blend > 0f)
            {
                _blend = MathF.Max(0f, _blend - elapsed / BLEND_OUT);
            }
        }

        /// <summary>
        /// The world's seconds in this frame's <paramref name="elapsed"/> wall seconds, asked after <see cref="Update"/> has
        /// stepped the beat: the frame's own seconds when no beat is slowing it, and on the frame it begins (the crossing is
        /// found after the step).
        /// </summary>
        public float Slowed(float elapsed) => _running && !_skipped ? WorldAt(_age) - WorldAt(_age - elapsed) : elapsed;

        /// <summary>Lets a press end the beat, once it is <see cref="SKIP_AFTER"/> old. True when it did.</summary>
        public bool TrySkip()
        {
            if (!_running || _skipped || _age < SKIP_AFTER) return false;
            _skipped = true;
            return true;
        }

        /// <summary>Lets the camera go, which starts the blend back. Called when the ending is shown.</summary>
        public void Release() => _running = false;

        /// <summary>Back to nothing — a fresh level has no loss behind it.</summary>
        public void Reset()
        {
            _running = false;
            _skipped = false;
            _blend = 0f;
            _age = 0f;
        }

        /// <summary>The world's pace at wall second <paramref name="t"/> of the beat.</summary>
        internal float PaceAt(float t)
        {
            if (t <= 0f) return 1f;
            if (t < EASE_DOWN) return 1f - (1f - SLOW_PACE) * Smooth(t / EASE_DOWN);

            float up = EASE_DOWN + HoldSeconds;
            if (t < up) return SLOW_PACE;
            if (t < up + EASE_UP) return SLOW_PACE + (1f - SLOW_PACE) * Smooth((t - up) / EASE_UP);
            return 1f;
        }

        /// <summary>
        /// The world's seconds lived by wall second <paramref name="t"/> of the beat: <see cref="PaceAt"/>'s integral in closed
        /// form, and <paramref name="t"/> itself before the beat (the world ran at 1 until the crossing).
        /// </summary>
        internal float WorldAt(float t)
        {
            if (t <= 0f) return t;

            float gap = 1f - SLOW_PACE;
            if (t < EASE_DOWN) return t - gap * EASE_DOWN * SmoothIntegral(t / EASE_DOWN);

            float atDown = EASE_DOWN - gap * EASE_DOWN * 0.5f;
            float up = EASE_DOWN + HoldSeconds;
            if (t < up) return atDown + SLOW_PACE * (t - EASE_DOWN);

            float atUp = atDown + SLOW_PACE * HoldSeconds;
            if (t < up + EASE_UP) return atUp + SLOW_PACE * (t - up) + gap * EASE_UP * SmoothIntegral((t - up) / EASE_UP);

            float atEnd = atUp + SLOW_PACE * EASE_UP + gap * EASE_UP * 0.5f;
            return atEnd + (t - up - EASE_UP);
        }

        //The smoothstep 3x² − 2x³ and its integral from 0, x³ − x⁴/2 (a half at 1)
        private static float Smooth(float x) => x * x * (3f - 2f * x);
        private static float SmoothIntegral(float x) => x * x * x * (1f - 0.5f * x);

        public string Describe() => FormattableString.Invariant(
            $"looking at ({_aim.X:F1}, {_aim.Y:F1}, {_aim.Z:F1}) from ({_to.X:F1}, {_to.Y:F1}, {_to.Z:F1}), {new Vector2(_to.X - _aim.X, _to.Z - _aim.Z).Length():F1} out, the world at {SLOW_PACE:F2} over {EASE_DOWN:F2} + {HoldSeconds:F2} + {EASE_UP:F2} s, the lens in over {MOVE_IN:F2} s of the world's");
    }
}
