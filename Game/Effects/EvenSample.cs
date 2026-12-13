namespace BS3D.Effects
{
    /// <summary>
    /// <b>A fixed-size sample spread evenly over a walk</b> (review pass 25, #400): reservoir sampling, so the items kept when
    /// a walk finds more than there is room for are an even draw over all of them and not the first ones it met. The walk over
    /// the cluster goes level by level and row by row, so a list cut at its capacity kept one edge of a wide sheet in the net
    /// and the sparks, the net's hot spots and the loss's aim all came from that edge.
    /// <para>
    /// The draw is a hash of the count, not a random number, so the same walk keeps the same items on every frame: the
    /// sparks and the spots stay where they are while the sheet does, and a run repeats.
    /// </para>
    /// </summary>
    internal static class EvenSample
    {
        /// <summary>
        /// Where the item a walk has just met goes in a sample of <paramref name="capacity"/>: <paramref name="seen"/> counts the
        /// items met so far, this one included (1 for the first). Its own slot while there is room; once full, the slot of the
        /// one it replaces, with the chance <c>capacity / seen</c> every item has to be in the sample, or -1 to leave it out.
        /// </summary>
        internal static int Slot(int seen, int capacity)
        {
            if (seen <= capacity) return seen - 1;

            uint h = (uint)seen * 0x9E3779B1u;
            h ^= h >> 15;
            h *= 0x2C1B3C6Du;
            h ^= h >> 12;
            h *= 0x297A2D39u;
            h ^= h >> 15;

            int pick = (int)(h % (uint)seen);
            return pick < capacity ? pick : -1;
        }
    }
}
