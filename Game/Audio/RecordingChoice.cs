namespace BS3D.Audio
{
    /// <summary>
    /// Which of one family's recordings the next chain head plays (#486, #1200, #1407). <c>GameMusic</c> keeps one per
    /// family and asks it whenever it builds a chain; it has no voice and no device, so the tests compile the same lines.
    /// <para>
    /// <b>The choice is made when the level is built and holds until another is built.</b> A level states its place in
    /// its chapter (<see cref="State"/>), and once a head is built the recording it played is held as well. Continue from
    /// the main menu builds a new chain without building the level again, and until #1407 it took the recording after the
    /// level's own.
    /// </para>
    /// <para>
    /// Where no place is stated (a level outside any set) the rotation picks: the recording after the last one played.
    /// </para>
    /// </summary>
    internal sealed class RecordingChoice
    {
        private readonly int _count;

        //The rotation: the recording after the last one played
        private int _next;

        //What every head plays until the next statement: the stated place, then whatever was built. -1 leaves it to the rotation
        private int _held = -1;

        /// <param name="count">How many recordings the family has, at least one.</param>
        internal RecordingChoice(int count) => _count = count;

        /// <summary>The recording the next chain head is built from.</summary>
        internal int Head => _held >= 0 ? _held : _next;

        /// <summary>
        /// What a level says as it is built: its place in its chapter, wrapped round the family, or -1 to leave it to
        /// the rotation.
        /// </summary>
        internal void State(int place) => _held = place >= 0 ? place % _count : -1;

        /// <summary>A head was built from <paramref name="variant"/>: it is the level's from here on.</summary>
        internal void Played(int variant)
        {
            _held = variant;
            _next = (variant + 1) % _count;
        }

        /// <summary><paramref name="variant"/> cannot be read: the one after it is tried instead.</summary>
        internal void Skip(int variant)
        {
            _held = -1;
            _next = (variant + 1) % _count;
        }
    }
}
