using Microsoft.Xna.Framework;
using System;

namespace BS3D.Effects
{
    /// <summary>
    /// The camera's glance at the barrel's glass at the last three shots (#1292): the lens dips from the player's pose to the
    /// balls still in the tube, rests on them and goes back. The owner asked for it with a "maybe", so a run can leave it out
    /// (<c>barrelglance=off</c>), and the rest of the warning stands without it.
    /// <para>
    /// <b>A takeover like the others</b>: a pose and a <see cref="Blend"/> the camera path lerps over the play's own, and
    /// <c>CameraTakeoverEngaged</c> counts it. So for its <see cref="SECONDS"/> the gun does not answer and the aim stays exactly
    /// where it was, the play clock stands still (#1045's rule for every camera animation), the endings wait, and fire lets go of
    /// it (<see cref="TrySkip"/>), the next press being a shot again. A drop worth watching takes the lens from it
    /// (<see cref="Release"/>).
    /// </para>
    /// <para>
    /// <b>It looks down, not round.</b> The play lens stands behind the gun and over it, looking along the barrel at the field.
    /// The glance keeps that side and that heading and comes forward and down until the tube fills the middle of the frame, so the
    /// way there and back is one short nod and the player never loses which way they were facing.
    /// </para>
    /// </summary>
    internal sealed class BarrelGlance
    {
        /// <summary>The nod down, the rest on the glass and the way back, in seconds.</summary>
        internal const float IN = 0.32f, HOLD = 0.5f, OUT = 0.34f;

        /// <summary>The whole of it: the longest it holds the gun from the player.</summary>
        internal const float SECONDS = IN + HOLD + OUT;

        //A press this soon after it begins is the shot the player was already making, not an answer to it: the drop's lockout, shorter
        internal const float SKIP_LOCKOUT = 0.2f;

        //Where the lens comes to, from the middle of the balls in the tube: this far off, straight out of the tube's open side tipped
        //back by this much of the bearing, and a little to the right. Off the tube and not off the ground, so the balls are a row
        //across the frame whether the barrel lies low or stands up: a lens at a fixed height looked down into the drain past a
        //raised barrel
        private const float STAND_OFF = 8.4f, TIP_BACK = 0.8f, SIDE = 1.3f;

        //How far past the middle of the balls it looks, along the barrel: the tube sits under the middle of the frame and the
        //toast, which stands just over it, covers none of them
        private const float LOOK_PAST = 1.6f;

        private bool _running;
        private float _elapsed, _blend;

        /// <summary>Whether it has the lens, or is still giving it back.</summary>
        public bool Engaged => _running || _blend > 0f;

        /// <summary>How much of this pose is mixed into the player's, 0 to 1, eased both ways.</summary>
        public float Blend => _blend * _blend * (3f - 2f * _blend);

        public Vector3 Position { get; private set; }
        public Vector3 Target { get; private set; }

        /// <summary>
        /// Takes the lens to the balls in the tube, whose middle is <paramref name="glass"/>, the barrel pointing along
        /// <paramref name="aim"/>.
        /// </summary>
        public void Begin(Vector3 glass, Vector3 aim)
        {
            _running = true;
            _elapsed = 0f;

            //The bearing flattened; straight up has none, and any will do
            Vector3 flat = new(aim.X, 0f, aim.Z);
            flat = flat.LengthSquared() < 1e-4f ? Vector3.Forward : Vector3.Normalize(flat);
            Vector3 right = Vector3.Cross(flat, Vector3.Up);

            Vector3 open = Vector3.Cross(right, aim);
            Position = glass + Vector3.Normalize(open - flat * TIP_BACK) * STAND_OFF + right * SIDE;
            Target = glass + aim * LOOK_PAST;
        }

        public void Update(float elapsed)
        {
            if (_running)
            {
                _elapsed += elapsed;
                _blend = MathF.Min(1f, _blend + elapsed / IN);
                if (_elapsed >= IN + HOLD) _running = false;
            }
            else _blend = MathF.Max(0f, _blend - elapsed / OUT);
        }

        /// <summary>Lets go of it early, for a press of fire. False when there is nothing to let go of.</summary>
        public bool TrySkip()
        {
            if (!_running || _elapsed < SKIP_LOCKOUT) return false;

            _running = false;
            return true;
        }

        /// <summary>Lets go of it for something with more right to the lens.</summary>
        public void Release() => _running = false;

        /// <summary>Back to nothing: a fresh level.</summary>
        public void Reset()
        {
            _running = false;
            _elapsed = _blend = 0f;
        }
    }
}
