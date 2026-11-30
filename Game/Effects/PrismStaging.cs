namespace BS3D.Effects
{
    /// <summary>
    /// <b>Using the Prism is a moment</b> (#1273): the session's state of its two beats on the wall clock, which
    /// <c>GameplayScreen</c> wires to the gun, the lens and the hand. The owner's ruling (2026-11-30): an effect like the
    /// Cut's, in the rainbow's colours.
    /// <list type="number">
    /// <item><description><b>The press</b> (<see cref="Press"/>): the round in the bore has just become a rainbow ball and
    /// charges - the rainbow rays round the muzzle and the collar flare with <see cref="Charge"/>, the pad's hold rises under
    /// both triggers (<see cref="PadHold"/>) and clicks as it tops out (<see cref="ToppedOut"/>). The Cut's curve
    /// (<see cref="CutBeats.Charge"/>) and, for now, the Cut's charge sound.</description></item>
    /// <item><description><b>The flight</b> (<see cref="Fired"/>): the lens pinches as a rainbow ball leaves the barrel
    /// (<see cref="FovScale"/>), whether the Prism made it or the level dealt it.</description></item>
    /// </list>
    /// The third beat, the impact, is the world's and holds no state here: a burst of rainbow plasma in the blasts' own
    /// slots (<c>Blasts.Prism</c>, <see cref="PrismBeats"/>). <b>Never in the way</b>: nothing here changes a rule or the
    /// score, the press holds nothing back (the round can be fired at any moment of it), and nothing slows the world (#1046).
    /// A pause stops the clock that feeds it.
    /// </summary>
    internal sealed class PrismStaging
    {
        //The beats' ages on the wall clock. Negative is "not running".
        private float _pressAge = -1f;
        private float _fireAge = -1f;

        /// <summary>How charged the rainbow ball in the bore is now, 0 to 1 (<see cref="CutBeats.Charge"/>): 0 unless a press
        /// is behind it, so a rainbow ball the level dealt reaches the muzzle without a flare.</summary>
        public float Charge => CutBeats.Charge(_pressAge);

        /// <summary>The lens's field of view as a multiple of what it would be: the flight's pinch.</summary>
        public float FovScale => CutBeats.FovScale(_fireAge);

        /// <summary>The press: the round in the bore has just become a rainbow ball. Starts the charge.</summary>
        public void Press() => _pressAge = 0f;

        /// <summary>The rainbow ball was taken back out of the round before it was fired (#1277): the charge and the pad's hold stop.</summary>
        public void Disarm()
        {
            _pressAge = -1f;
            ToppedOut = false;
        }

        /// <summary>The flight: a rainbow ball has just left the barrel. Starts the lens's pinch and ends the press, whose
        /// round is gone.</summary>
        public void Fired()
        {
            _fireAge = 0f;
            _pressAge = -1f;
        }

        /// <summary>
        /// What the press asks of the pad this frame: the Cut's rising hold on the body and trigger motors
        /// (<see cref="CutRumble.Charge"/>), all zero when no press is charging. A hold is asked every frame it lasts and is
        /// gone the first frame it is not, so the session hands this on every frame.
        /// </summary>
        public (float Left, float Right, float LeftTrigger, float RightTrigger) PadHold =>
            _pressAge < 0f ? default : CutRumble.Charge(_pressAge);

        /// <summary>Whether the charge topped out on the last <see cref="StepWall"/>: the session's cue for the click under both triggers.</summary>
        public bool ToppedOut { get; private set; }

        /// <summary>The two beats by <paramref name="elapsed"/> seconds of the wall clock.</summary>
        public void StepWall(float elapsed)
        {
            ToppedOut = false;

            if (_pressAge >= 0f)
            {
                float before = _pressAge;
                _pressAge = System.MathF.Min(_pressAge + elapsed, CutBeats.PRESS_SECONDS);

                //On the frame it crosses the top, whatever the frame's length
                ToppedOut = before < CutBeats.CHARGE_SECONDS && _pressAge >= CutBeats.CHARGE_SECONDS;
            }

            if (_fireAge >= 0f)
            {
                _fireAge += elapsed;
                if (_fireAge >= CutBeats.PINCH_IN_SECONDS + CutBeats.PINCH_OUT_SECONDS) _fireAge = -1f;
            }
        }

        /// <summary>Everything at rest: a new level, a retry.</summary>
        public void Reset()
        {
            _pressAge = _fireAge = -1f;
            ToppedOut = false;
        }
    }
}
