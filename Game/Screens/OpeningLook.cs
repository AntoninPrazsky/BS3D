using BS3D.Effects;
using Microsoft.Xna.Framework;
using System;

namespace BS3D.Screens
{
    /// <summary>
    /// <b>The one look round the result page takes while its picture is sharp</b> (#430, once an ending since #1300), laid by
    /// <see cref="ResultPage"/> over the front end's own orbit: up at the celebration, held, and back down. Pure figures off a
    /// clock, so the tests fly it with no device. <see cref="WanderingLens"/> takes the lens over as it ends.
    /// <para>
    /// <b>The glance, at the fireworks.</b> The shells burst 44 to 122 units over the island, a ceiling tuned against
    /// the PLAY camera, which looks up at the cluster, so anything lower falls behind it and is never seen. The result page then
    /// hands the camera to the menu orbit, which looks level across the arena at the trophy, and the show goes off above the
    /// frame. So the page looks UP, rather than the shells being brought down: they are launched on the clear, while the gun's
    /// view is still up, and a player who has just won should be shown the arena AND the sky.
    /// </para>
    /// <para>
    /// <b>The look over the stage, where the show has something burning on it</b> (<see cref="CelebrationLook.OverTheStage"/>,
    /// #1401): the owner on the big top's gold sparks, "they are hardly seen, because the camera rises at once and looks up;
    /// perhaps it should pull back a little". The lens stands further out and low, by the edge of the tub's cap, waits
    /// <see cref="STAGE_WAIT"/> with the whole rim before it, and only then rises, less than the glance does. From down there
    /// the rim is so little under the horizon that it stays along the bottom of the frame with the roof over it.
    /// </para>
    /// <para>
    /// <b>The look over the lake, for the cavern's beams of light and their image in the water</b>
    /// (<see cref="CelebrationLook.OverTheLake"/>, #1402): the owner, "the prismatic refraction is hardly seen; the camera should
    /// pull back more, ideally with its reflection in the lake too". The glance left the shore as the beams opened, and no lens
    /// that looks up sees water. So the lens stands out over the lake, looks a little down for <see cref="LAKE_WAIT"/>, with the beams, their
    /// image and the climbing fireflies in one frame, and rises to the vault as the last of the swarm settles.
    /// </para>
    /// </summary>
    internal sealed class OpeningLook
    {
        //SLOWER since #480: the owner found the 1.6 s rise read as the camera falling onto its back, a comfort
        //complaint rather than a framing one. The rise (and the matching fall) is doubled, which halves the
        //peak rate of the SmoothStep - 43 world units a second at the top of the ease became 22; the hold stays.
        //ONCE since #1300, while the picture is sharp: it came round every 12.7 s for as long as the shells flew, most of
        //that under the blur, and the owner called it robotic. What follows it is the wandering lens.
        internal const float RISE = 3.2f;
        internal const float HOLD = 3.2f;

        //How far the aim point is lifted at the top of a glance, in world units. It was 46 until #722 - the burst
        //zone's own floor, which put the whole zone in shot (#430) - and 46 measured, from the camera's own base
        //position and target, as a pitch of 52 degrees at the top on a 60 degree lens: the top EDGE of the frame at
        //82, which is what the owner meant by "almost 90 degrees upward" and "as if we had fallen on our backs"
        //(the orbit's own pitch at rest is under 4 degrees, so it is the glance and only the glance). 28 is a pitch
        //of 38 degrees, and the lens widens by FOV_WIDEN_DEGREES as the aim rises so the frame's top edge
        //stays at 72 and most of the burst zone with it; what the smaller pitch costs is the highest shells, which
        //now leave the top of the frame. Chosen by eye on a bright and a dark scene against the candidates 34, 28 and
        //22 with the lens widened by 0, 8 and 10 degrees (the pictures are on #722).
        internal const float HEIGHT = 28f;

        //How much the lens widens at the top of a glance, in degrees, on the same smoothstep as the lift so there is
        //nothing new to feel: the zone fits at the smaller pitch, and the page's own text and the cup are unaffected.
        internal const float FOV_WIDEN_DEGREES = 8f;

        /// <summary>How long the look over the stage stays level on it before it rises.</summary>
        internal const float STAGE_WAIT = 1.2f;

        //Where it stands: this far out from the axis, against the orbit's 38 at 16:9 (a narrower window's orbit is further out
        //already and stays there). Past the ring's curb and inside the king poles (CircusSceneConfig: 41 and 46), so
        //no pole ever passes before the lens
        internal const float STAGE_RADIUS = 42f;

        //And this high: four units over the cap, as low as the orbit itself may come (BackdropScreen.LENS_FLOOR_Y)
        internal const float STAGE_LENS_Y = Prazsky.Core.Render.ArenaIsland.TOP_Y + 4f;

        //How far over the orbit's own aim it looks while it waits, and how much further at the top
        internal const float STAGE_AIM = 4f, STAGE_HEIGHT = 10f;

        //And how much wider than the orbit's lens it is throughout, in degrees
        internal const float STAGE_FOV_WIDEN_DEGREES = 12f;

        /// <summary>
        /// How long the look over the lake stays on the water. A clear shows the cavern for 1.65 s from beside the gun and the
        /// release takes 2.5 s more, so of a wait under 4 s too little is left with the lens out there.
        /// </summary>
        internal const float LAKE_WAIT = 4f;

        //Where it stands: as far out as the hall's open air goes, less an arm's length. No column, crystal or hanging tip comes inside
        //that air, and no beam does (CavernBeams.KEEP_OFF): from further out one could pass between the lens and the island,
        //over which the hall's lights are not drawn
        internal const float LAKE_RADIUS = Prazsky.Core.Render.CavernChamber.ARENA_AIR_RADIUS - 2f;

        //As high as the orbit itself over a bare island, 37 units over the water: from this far out the island hides half of the frame's
        //width at the most, and the water lies to both sides of it. From higher the mirror is duller, being looked into more steeply
        internal const float LAKE_LENS_Y = 3f;

        //Under the orbit's own aim while it waits, 7 degrees down: the crystals and the beams about the middle of the frame, to either side
        //of the page's plates, their image under them, and the climbing fireflies still in at the top. Then as far up from there as
        //brings the vault over the island in, 27 degrees, with the shore's crystals along the bottom edge
        internal const float LAKE_AIM = -8f, LAKE_HEIGHT = 32f;

        /// <summary>How long it stays on the vault: under <see cref="HOLD"/>, because after a win it is up there at 8.9 s of the show and an
        /// ordinary show's last fireflies are out at 12.2.</summary>
        internal const float LAKE_HOLD = 2f;

        //And how much wider than the orbit's lens it is throughout, in degrees: the beams and the water are to either side of the island
        internal const float LAKE_FOV_WIDEN_DEGREES = 12f;

        //A look that stands off before it rises: how long it waits, how far out and how high the lens stands, how far over the
        //orbit's own aim it looks while it waits and how much further at the top, how long it stays up there, and what it widens by, in degrees
        private readonly record struct StandOff(float Wait, float Radius, float LensY, float Aim, float Height, float Hold, float Widen);

        private static readonly StandOff STAGE = new(STAGE_WAIT, STAGE_RADIUS, STAGE_LENS_Y, STAGE_AIM, STAGE_HEIGHT, HOLD, STAGE_FOV_WIDEN_DEGREES);
        private static readonly StandOff LAKE = new(LAKE_WAIT, LAKE_RADIUS, LAKE_LENS_Y, LAKE_AIM, LAKE_HEIGHT, LAKE_HOLD, LAKE_FOV_WIDEN_DEGREES);

        private float _clock;

        /// <summary>Which look this ending's is.</summary>
        public CelebrationLook Look { get; private set; }

        /// <summary>How long the whole of it is: when the lens is the orbit's again, and the wandering may begin.</summary>
        public float Seconds => Wait + 2f * RISE + Hold;

        private float Wait => Look == CelebrationLook.Up ? 0f : From.Wait;

        private float Hold => Look == CelebrationLook.Up ? HOLD : From.Hold;

        //Where a look that stands off stands
        private StandOff From => Look == CelebrationLook.OverTheLake ? LAKE : STAGE;

        /// <summary>A new ending: its look is still to come.</summary>
        public void Reset()
        {
            _clock = 0f;
            Look = CelebrationLook.Up;
        }

        /// <summary>
        /// Advances the look by <paramref name="elapsed"/> seconds. It begins only while a win is being celebrated
        /// (<paramref name="lit"/>), a camera that pitches up at an empty sky reads as a fault, and no later than the page's
        /// <see cref="Seconds"/>; once begun it is flown to its end, whatever the celebration does: dropped where it stood
        /// when the last shell died, the camera fell 35 degrees in one frame (#1300).
        /// </summary>
        /// <param name="sincePage">Seconds since the page opened.</param>
        /// <param name="look">Which look this celebration asks for; read as the look begins and kept.</param>
        public void Update(float elapsed, float sincePage, bool lit, CelebrationLook look)
        {
            if (_clock <= 0f)
            {
                if (!lit || sincePage >= Seconds) return;
                Look = look;
            }

            _clock = MathF.Min(_clock + elapsed, Seconds);
        }

        /// <summary>
        /// Lays the look over the orbit's own pose, before the page's release blend: the first seconds, when the page is still
        /// easing off the gun's pose, are then not yanked upward as well.
        /// </summary>
        /// <param name="widen">
        /// What the lens widens by over everything, in degrees: the glance's, which goes with the lift alone and past the release
        /// blend. The other two widen the orbit's own field of view instead and give 0 here.
        /// </param>
        public void Apply(ref Vector3 position, ref Vector3 target, ref float fieldOfView, out float widen)
        {
            widen = 0f;
            if (_clock <= 0f) return;

            //Smoothstep at both ends, for the reason the release blend gives: a linear rise starts with a lurch, and a camera
            //that lurches upward at the sky reads as the frame being dragged rather than as somebody looking
            float up = Ease((_clock - Wait) / RISE);
            float down = Ease((_clock - Wait - RISE - Hold) / RISE);

            if (Look == CelebrationLook.Up)
            {
                float lift = (up - down) * HEIGHT;
                target.Y += lift;
                widen = FOV_WIDEN_DEGREES * (lift / HEIGHT);
                return;
            }

            //Out there from the look's first moment, which the release blend carries the lens to, and back on the orbit as it ends
            StandOff from = From;
            float stand = 1f - down;
            float radius = MathF.Sqrt(position.X * position.X + position.Z * position.Z);
            float reach = MathHelper.Lerp(1f, MathF.Max(from.Radius / radius, 1f), stand);
            position = new Vector3(position.X * reach, MathHelper.Lerp(position.Y, from.LensY, stand), position.Z * reach);
            target.Y += from.Aim * stand + from.Height * (up - down);
            fieldOfView += MathHelper.ToRadians(from.Widen) * stand;
        }

        private static float Ease(float t) => MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(t, 0f, 1f));
    }
}
