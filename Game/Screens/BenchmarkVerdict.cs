namespace BS3D.Screens
{
    /// <summary>
    /// What a finished benchmark recommends (#988): read from the numbers alone, never from the device's name, so a machine
    /// nobody has seen (the next Pi, an unknown GPU) needs no code. One step at a time, as the adaptive probe steps, because
    /// the run measured one tier and a tier's cost is not a scale factor of another's: a tier that drops frames in any scene
    /// recommends the one under it, a tier that holds the refresh everywhere with room to spare recommends the one over it,
    /// and anything between keeps the tier. Offered on the result page, never applied unasked. Pure: <c>BenchmarkVerdictTests</c>.
    /// <para>
    /// The steps walk the ladder (<see cref="QualityLevels.StepOnLadder"/>), never the enum's numbers, so <b>a Low run that
    /// drops frames recommends Potato</b> (#1275, the owner's ruling of 2026-11-30: "offer Potato on Windows too"): a
    /// Ryzen 7 2700U dropped 82 to 99.9 % of every tour's frames at Low and was told "recommends Low", while Potato held
    /// every tour at under 6 ms. Potato is a renderer chosen at a start, so the page offers it for the next one.
    /// </para>
    /// </summary>
    internal static class BenchmarkVerdict
    {
        //More than this share of a scene's frames over the refresh's budget is dropping frames
        internal const float DROPS = 0.05f;

        //Every scene's 99th percentile under this share of the budget is room to spare for the tier above
        internal const float ROOM = 0.6f;

        /// <summary>
        /// The tier to offer after a run at <paramref name="tier"/>, and the index of the scene that decided it (-1 when every
        /// scene did, or none). Potato and an empty run keep the tier.
        /// </summary>
        internal static QualityLevel Recommend(QualityLevel tier, FrameStats.Summary[] results, int count, out int decidedBy)
        {
            decidedBy = -1;
            if (count <= 0 || tier == QualityLevel.Potato) return tier;

            int worst = 0;
            bool roomEverywhere = true;
            for (int i = 0; i < count; i++)
            {
                if (results[i].OverBudgetShare > results[worst].OverBudgetShare) worst = i;
                if (results[i].P99 > results[i].BudgetMilliseconds * ROOM) roomEverywhere = false;
            }

            //Low's step down is Potato (#1275)
            if (results[worst].OverBudgetShare > DROPS)
            {
                decidedBy = worst;
                return tier.StepOnLadder(-1);
            }

            //Held at the top: never Ultra on a phone (#1060, PhoneTiers), whose row has none
            return roomEverywhere ? tier.StepOnLadder(+1) : tier;
        }
    }
}
