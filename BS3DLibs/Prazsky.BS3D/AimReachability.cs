using Microsoft.Xna.Framework;
using Prazsky.BS3D.GameObjects;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using System;

namespace Prazsky.BS3D
{
    /// <summary>
    /// Whether every cell of a field can actually be shot at — the check that says a level is finishable before
    /// anyone tries to finish it.
    /// <para>
    /// The awkward cell is never the far one. A shot fired from the near side of the orbit has the <b>smallest</b>
    /// horizontal separation to cross and therefore needs the <b>steepest</b> elevation, so the test is the facing
    /// shot: put the carriage on the same side as the cell and ask what elevation that demands. If the steepest
    /// such cell asks for more than the gun's clamp allows, that cell can never be cleared and the level cannot
    /// be finished.
    /// </para>
    /// <para>
    /// It lived in the Testbed as a routine that wrote three lines to the console (#76 hoists it). Writing
    /// nothing is the point of the move: a pure function of a map and a gun's orbit geometry — no simulation, no
    /// graphics device, no live <see cref="Cannon"/> instance — can be called from the map editor's save path,
    /// which is what makes it worth more than a diagnostic. <b>Presentation stays with the caller</b>: the
    /// Testbed's <c>[aimcheck]</c> lines are a documented CLI surface that a verification script reads, so those
    /// exact strings belong in the Testbed, formatted from the facts below.
    /// </para>
    /// <para>
    /// <b>⚠ IT DOES NOT KNOW ABOUT GRAVITY WELLS, AND THAT IS THE RULING RATHER THAN AN OVERSIGHT (#332).</b>
    /// What this asks is whether the <b>gun can be laid on a cell at all</b> — a question about the barrel's
    /// clamps and the orbit's geometry, and a curve changes neither: a well bends where a shot <i>ends up</i>,
    /// not what the barrel can be pointed at. So every answer here stays true. What changes is what the answer
    /// is worth: on a field with wells it becomes <b>necessary but no longer sufficient</b>, because a cell the
    /// gun can face may be one every straight line into it gets pulled off, and a cell it cannot face may be
    /// reachable on a curve. Teaching this function about curvature would mean integrating a trajectory per
    /// cell per orbit angle, for an answer that is still only about one straight aim out of a continuum.
    /// </para>
    /// <para>
    /// <b>⚠ IT HAS NEVER REPORTED A FAILURE, AND ON A TALL FIELD IT STRUCTURALLY CANNOT (#527).</b> A
    /// <c>PASS</c> here is worth much less than it reads as, for two separate reasons:
    /// <list type="bullet">
    /// <item><description>
    /// On a field taller than the camera frames, the <c>maxElevation</c> it is handed is
    /// <c>GameplayScreen.SolveElevationLimit</c>'s output — which is <b>this same function's own
    /// <c>WorstElevation</c> over the same band plus a margin</b>, deliberately, so that the limit and the
    /// check policing it cannot disagree. The comparison is therefore arithmetic against itself, and the
    /// only way it can still fail is the steepest cell exceeding <see cref="Cannon.MaxElevation"/> outright
    /// — which is a question about the gun's own clamp, not about the band.
    /// </description></item>
    /// <item><description>
    /// On every other field the gun is stood back far enough to frame the whole of it, so the facing shot is
    /// never steep. Measured over the campaign on 2026-09-19 (another session, on the Game's real geometry
    /// rather than the generator's): every cell of every level reachable, the hardest shapes in the
    /// pack then — <c>Column</c> 11×11×34, <c>Horn</c>, <c>Colossus</c> (hand-drawn until #849), <c>Highwall</c> (a
    /// Quarry level until #742) — included.
    /// </description></item>
    /// </list>
    /// It is kept rather than deleted because it is the guard against the geometry moving: it would fire the
    /// day a fit stood the gun close enough to a field to look up past its clamp, and that is worth a line in
    /// the log. But <b>do not take a pass from it as an answer about a level</b>, which is what
    /// <c>BestPractices.md</c> §10 was written about.
    /// </para>
    /// <para>
    /// <b>What says a level with wells is finishable is <c>Tools/LevelGen</c>'s sag probe</b>, which fires real
    /// shots and — since #332 — sweeps them with <c>ShotPlacement.TryFindFirstHitCurved</c> off the level's own
    /// wells, so it plays the game the player plays. The static half of the gate is the generator's refusal of
    /// a <i>buried</i> well: one with no open space inside its own reach bends nothing, which is a special that
    /// does nothing.
    /// </para>
    /// </summary>
    public static class AimReachability
    {
        /// <summary>
        /// Runs the facing-shot test over every cell of <paramref name="map"/>.
        /// </summary>
        /// <param name="map">The field. Read only; its own centred world positions are what the test measures.</param>
        /// <param name="orbitRadius">How far out the gun's carriage orbits the field's centre.</param>
        /// <param name="trunnionsY">The height the barrel pivots at — the shot's origin in Y.</param>
        /// <param name="maxElevation">The gun's up-elevation clamp. A cell needing more than this is unreachable.</param>
        /// <param name="highestLevel">
        /// The topmost level to test. Defaults to every level, which is the right question for a field that
        /// is played whole. It is <b>not</b> the right question for a field taller than the camera frames:
        /// there the column reaches up out of shot and is delivered by the descending glass, so its upper
        /// levels are unreachable <i>now</i> by design and will be at the bottom of the frame by the time
        /// they matter. Asked of the whole of such a field the answer is "unfinishable", which is false —
        /// the caller passes the top of the band in play instead (the Game: the working band its clamp holds), and
        /// the question becomes the one worth asking: can the gun reach everything that is <i>in play</i>?
        /// </param>
        /// <param name="worldOffset">
        /// Where the lattice sits in the world. Zero — the default — is the Testbed's case, where the lattice
        /// frame <i>is</i> the world frame; the Game hangs level 0 at its cluster offset and must pass it — the
        /// hang the question is about, since nothing here knows the cluster moved. The Game's tall-level clamp
        /// asks about the band it held at the load, so it passes the load's hang (#842); a question about where
        /// the column is <i>now</i> passes the offset lowered by every descent of the glass since.
        /// <para>
        /// <b>Only Y matters and all three are taken anyway</b>, because the horizontal term is measured from
        /// the gun's orbit centre and the field is centred on it — so X and Z cancel today and would not if a
        /// field were ever hung off-axis. Getting this wrong is quiet and expensive: without it the Game's
        /// cells are measured at their lattice heights, which on a deep field is several units above where
        /// they actually hang, and every required elevation comes out too steep. That is exactly what the
        /// Game's first <c>[aimcheck]</c> line did — it reported a tall level's top cell at Y 23.3 when it
        /// hangs at 18.3, and called a level unfinishable that finishes.
        /// </para>
        /// </param>
        /// <param name="horizontalLimit">
        /// How far from the orbit centre a cell has to be within to be asked about. Unbounded by default,
        /// which is right for a field the cluster fills. A <b>tall</b> level is deliberately a narrow column
        /// inside a wider field, and the field's corners are growth room a ball can never occupy — asking
        /// whether the gun can look up at an empty corner is asking about a cell no shot will ever need, and
        /// on Column it was the only thing failing the check.
        /// </param>
        public static AimReachabilityResult Check(BallsMap map, float orbitRadius, float trunnionsY,
            float maxElevation, int highestLevel = int.MaxValue, Vector3 worldOffset = default,
            float horizontalLimit = float.MaxValue)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));

            int top = Math.Min(map.Levels - 1, highestLevel);

            int total = 0, unreachable = 0;
            float worstElevation = float.MinValue;
            XZLevel worstCell = default;
            float worstY = 0f;

            for (byte level = 0; level <= top; level++)
                for (byte x = 0; x < map.StageSizeX; x++)
                    for (byte z = 0; z < map.StageSizeZ; z++)
                    {
                        XZLevel cell = new(x, z, level);

                        if (!TryFacingElevation(map, cell, orbitRadius, trunnionsY, worldOffset, horizontalLimit,
                            out float facingElevation, out float worldY)) continue;

                        total++;
                        if (facingElevation > maxElevation) unreachable++;
                        if (facingElevation > worstElevation) { worstElevation = facingElevation; worstCell = cell; worstY = worldY; }
                    }

            return new AimReachabilityResult(total, unreachable, worstCell, worstY, worstElevation);
        }

        /// <summary>
        /// The highest level the gun can be laid on <b>whole</b>: every cell of it, and of every level under it, is a
        /// facing shot within <paramref name="maxElevation"/>. One less than the lowest level holding a cell that is not,
        /// so <c>-1</c> when not even level 0 is in reach and the field's top level when all of it is.
        /// <para>
        /// <see cref="Check"/>'s question asked upwards, cell for cell in the same arithmetic
        /// (<see cref="TryFacingElevation"/>): <see cref="Check"/> passes with this as its <c>highestLevel</c> and fails
        /// with one more. That agreement is what it is for. The Game holds a tall level's gun to a band, feeds the column
        /// down until its underside is in reach by <see cref="Check"/>, and deals the magazine from the colours hanging in
        /// reach by this (<see cref="MagazineDeal"/>, #1268): a deal that measured reach its own way would call a band
        /// empty that the feed had just called delivered.
        /// </para>
        /// <para>
        /// It reads cells and not balls, as <see cref="Check"/> does, so it is pure geometry: it changes with the hang
        /// (<paramref name="worldOffset"/>), the gun's stand and its clamp, and with nothing a shot does. It stops at the
        /// first cell out of reach, which on a banded field is a few levels up.
        /// </para>
        /// </summary>
        /// <inheritdoc cref="Check" path="/param"/>
        public static int HighestReachableLevel(BallsMap map, float orbitRadius, float trunnionsY, float maxElevation,
            Vector3 worldOffset = default, float horizontalLimit = float.MaxValue)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));

            for (byte level = 0; level < map.Levels; level++)
                for (byte x = 0; x < map.StageSizeX; x++)
                    for (byte z = 0; z < map.StageSizeZ; z++)
                        if (TryFacingElevation(map, new XZLevel(x, z, level), orbitRadius, trunnionsY, worldOffset,
                            horizontalLimit, out float facingElevation, out _) && facingElevation > maxElevation)
                            return level - 1;

            return map.Levels - 1;
        }

        /// <summary>
        /// The elevation the facing shot at one cell demands, and the cell's world height; false for a cell beyond
        /// <paramref name="horizontalLimit"/>, which is not asked about. The one copy of the arithmetic
        /// <see cref="Check"/> and <see cref="HighestReachableLevel"/> share.
        /// </summary>
        private static bool TryFacingElevation(BallsMap map, XZLevel cell, float orbitRadius, float trunnionsY,
            Vector3 worldOffset, float horizontalLimit, out float facingElevation, out float worldY)
        {
            Vector3 world = map.GetRealCenteredPosition(cell) + worldOffset;
            float cellHorizontal = MathF.Sqrt(world.X * world.X + world.Z * world.Z);

            worldY = world.Y;
            facingElevation = 0f;

            if (cellHorizontal > horizontalLimit) return false;

            //Facing shot: the gun on the same side as the cell, so the horizontal separation is the
            //smallest it can be and the elevation the steepest. Floored at 1 so a cell directly under
            //the carriage cannot divide the angle by nothing.
            float facingSeparation = MathF.Max(orbitRadius - cellHorizontal, 1f);
            facingElevation = MathF.Atan2(world.Y - trunnionsY, facingSeparation);

            return true;
        }
    }

    /// <summary>
    /// What <see cref="AimReachability.Check"/> found: how many cells were tested, how many the gun cannot reach,
    /// and which single cell asked for the most elevation. A readonly struct carrying facts and no strings — the
    /// caller decides whether they become a console line, a dialog or a refused save.
    /// </summary>
    public readonly struct AimReachabilityResult
    {
        /// <summary>Cells tested — every cell of the field, occupied or not, since a shot may have to reach any.</summary>
        public readonly int TotalCells;

        /// <summary>Cells that need more up-elevation than the clamp allows. Any at all makes the field unfinishable.</summary>
        public readonly int UnreachableCells;

        /// <summary>The cell that asked for the most elevation — the one to look at when this fails.</summary>
        public readonly XZLevel WorstCell;

        /// <summary>That cell's world height.</summary>
        public readonly float WorstCellY;

        /// <summary>The elevation it demands, in radians, to be compared against the gun's clamp.</summary>
        public readonly float WorstElevation;

        public AimReachabilityResult(int totalCells, int unreachableCells, XZLevel worstCell, float worstCellY,
            float worstElevation)
        {
            TotalCells = totalCells;
            UnreachableCells = unreachableCells;
            WorstCell = worstCell;
            WorstCellY = worstCellY;
            WorstElevation = worstElevation;
        }

        /// <summary>Every cell can be shot while facing it.</summary>
        public bool Pass => UnreachableCells == 0;
    }
}
