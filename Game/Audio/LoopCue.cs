namespace BS3D.Audio
{
    /// <summary>
    /// When a loop of the front end - the main menu's, the pause's - may start (#1415): not while the piece that announces a
    /// result, the win's fanfare or the loss's, is sounding or still being made. The fanfare is the player's reward and ends
    /// by itself, so the loop waits for it rather than cutting it off or playing over it. <c>GameMusic</c> keeps one per loop
    /// and asks it each time the loop could start; it has no voice and no device, so the tests compile the same lines.
    /// </summary>
    internal sealed class LoopCue
    {
        private bool _due;

        /// <summary>The loop is wanted and not sounding: it is to start as soon as it may.</summary>
        internal void Ask() => _due = true;

        /// <summary>The loop is no longer wanted. One still waiting never starts.</summary>
        internal void Withdraw() => _due = false;

        /// <summary>Whether the loop is to be started now: true once for each <see cref="Ask"/>.</summary>
        /// <param name="announcing">Whether a fanfare is sounding or on its way.</param>
        internal bool TakeStart(bool announcing)
        {
            if (!_due || announcing) return false;

            _due = false;
            return true;
        }
    }
}
