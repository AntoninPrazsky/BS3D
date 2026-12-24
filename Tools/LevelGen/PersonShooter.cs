using Prazsky.BS3D;
using Prazsky.BS3D.GameObjects;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using Prazsky.BS3D.Levels;
using Prazsky.BS3D.Physics;
using Prazsky.Core.Tools;
using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Linq;

namespace BS3D.Tools.LevelGen
{
    /// <summary>
    /// <b>A player that aims as a person does</b> (#1389), for <see cref="PersonProbe"/>: it looks at the cluster from sixteen
    /// stands round the level, sees at every one which cuts the loaded ball could make at any height, chooses one it can hit,
    /// and fires with a hand that is a little off.
    /// <para>
    /// The sag gate's own player (<c>SagProbe.PickAimTargets</c>) aims only at the lowest five courses and never misses, so a
    /// colour standing where it is hard to hit costs it nothing and a shot at the top that drops the level is never fired. The
    /// prototype Cymbals passed it, and the owner lost his streak on its magenta middle; this player gets nothing from 29 rounds of a hundred there.
    /// </para>
    /// <para>
    /// ⚠ <b>A model and not a person</b>: it plans one shot, uses no power-up, takes the flight as a straight line and does not wait for
    /// a swing to come round. On a tall field it aims in the band the probe deals from, as the gate's player does.
    /// </para>
    /// </summary>
    internal sealed class PersonShooter(PersonShooter.Habit habit) : SagProbe.IShooter
    {
        internal enum Habit
        {
            /// <summary>Any cut it can hit, the larger a target the likelier.</summary>
            Casual,

            /// <summary>The cut that drops the most: how the owner found the levels that a few shots aimed high brought down.</summary>
            High,

            /// <summary>
            /// Casual's cuts with no eye for the line: what hangs under it is never the reason for a shot. How often it loses, beside
            /// Casual, says what the line asks of a player (#1389).
            /// </summary>
            Careless,
        }

        /// <summary>One round as the player saw it and as it ended.</summary>
        internal sealed class Round
        {
            public BallType Colour;

            /// <summary>The loaded ball had a cut to be aimed at. False is a round the deal and the layout gave nothing to.</summary>
            public bool Aimed;

            /// <summary>Something hung under the line as the shot was laid, and whether such a cut would have dropped all of it.</summary>
            public bool UnderLine, CouldSave;

            /// <summary>Balls that left, 0 for a round that only stuck or flew past.</summary>
            public int Released;

            /// <summary>The nearest the lowest ball came to the line in the round's aftermath.</summary>
            public float Lowest = float.MaxValue;
        }

        /// <summary>
        /// The standard deviation of the hand, in degrees, both ways. An assumption: at 2 the player gets nothing from 29 rounds of a
        /// hundred of Cymbals' magenta, the colour the owner complained of, and from at most 18 of any colour of Maypole, Drape or Bellows.
        /// </summary>
        internal const float AIM_ERROR_DEGREES = 2f;

        /// <summary>Bearings the level is looked at from.</summary>
        private const int STANDS = 16;

        /// <summary>The step between two lines of sight, as a tangent: a little over half a degree.</summary>
        private const float RAY_STEP = 0.01f;

        /// <summary>A ball in flight touches a ball this far from its own centre, as the sag probe sweeps it.</summary>
        private static readonly float REACH = 2f * BallsConstraintsBuilder.BALL_RADIUS;

        /// <summary>The chance a cut has to have for the player to try it while there is another: even.</summary>
        private const float WORTH_TRYING = 0.5f;

        /// <summary>How near the line something has to hang for the player to look for the shot that drops it, in world units.</summary>
        private const float ALARM = 0.3f;

        /// <summary>Past this much air over the line one saving cut is as good as another, and the larger is taken.</summary>
        private const float SAVED = 1.5f;

        private const int EMPTY = 0;
        private const int GLASS = -1;
        private const int UNMATCHABLE = -2;

        /// <summary>One thing the loaded ball can do: the balls that would leave, whatever cell it lands in to do it.</summary>
        private sealed class Cut
        {
            public int Dropped;

            /// <summary>The lowest ball it would leave hanging, over the line, as everything stands now.</summary>
            public float LowestLeft;

            /// <summary>Lines of sight that make it, by stand.</summary>
            public readonly int[] Seen = new int[STANDS];

            /// <summary>The best chance of making it with the hand's error, from which stand, along which line.</summary>
            public float Chance;
            public int Stand, Ray;
        }

        /// <summary>What one stand sees: a grid of lines over the cluster's outline, and the cell each would land a ball in (-1 for none).</summary>
        private sealed class Outlook
        {
            public Vector3 From, Forward, Right, Up;
            public float Left, Bottom;
            public int Width, Height;
            public int[] Lands;

            public Vector3 Along(float column, float row) =>
                Vector3.Normalize(Forward + Right * (Left + column * RAY_STEP) + Up * (Bottom + row * RAY_STEP));
        }

        internal List<Round> Rounds { get; } = new();

        private static readonly float[] HAND = HandKernel();

        private int _sizeX, _sizeZ, _levels;
        private int[][] _neighbours;
        private ulong[] _signs;
        private int[] _colours;
        private float[] _heights;

        public bool TryAim(BallsMap map, PhysicsBall[,,] balls, Vector3 worldOffset, Vector3 ceilingCentre, float orbitRadius,
            int reachTop, BallType loaded, Random random, out Vector3 from, out Vector3 along)
        {
            from = along = default;
            Read(map, balls, out List<(PhysicsBall Ball, Vector3 Centre)> standing);

            Round round = new() { Colour = loaded };
            Rounds.Add(round);
            if (standing.Count == 0) return false;

            float lowest = float.MaxValue;
            foreach (float height in _heights) lowest = MathF.Min(lowest, height);

            Outlook[] outlooks = new Outlook[STANDS];
            for (int stand = 0; stand < STANDS; stand++)
                outlooks[stand] = Look(stand, orbitRadius, map, standing, worldOffset, ceilingCentre, reachTop);

            List<Cut> cuts = FindCuts(outlooks, (int)loaded + 1);
            List<Cut> worth = cuts.Where(c => c.Chance >= WORTH_TRYING).ToList();

            round.Aimed = cuts.Count > 0;
            round.UnderLine = lowest < 0f;
            round.CouldSave = round.UnderLine && worth.Any(c => c.LowestLeft > 0f);

            Cut choice = null;

            //SAVE FIRST, unless the player never looks: something hangs at the line, and one of the cuts takes it away
            if (habit != Habit.Careless && lowest < ALARM && worth.Count > 0)
            {
                choice = worth.OrderByDescending(c => MathF.Min(c.LowestLeft, SAVED)).ThenByDescending(c => c.Dropped).First();
                if (choice.LowestLeft <= lowest + ALARM) choice = null;
            }

            if (choice == null && cuts.Count > 0)
                choice = habit == Habit.High
                    ? cuts.OrderByDescending(c => c.Dropped * c.Chance).First()
                    : PickBySize(worth.Count > 0 ? worth : cuts, random);

            Outlook at;
            int ray;

            if (choice != null)
            {
                at = outlooks[choice.Stand];
                ray = choice.Ray;
            }
            else if (!TryParking(outlooks, (int)loaded + 1, random, out at, out ray)) return false;

            //The hand: a normal error both ways (Box and Muller's pair)
            double radius = Math.Sqrt(-2.0 * Math.Log(1.0 - random.NextDouble())), turn = MathHelper.TwoPi * random.NextDouble();
            float error = AIM_ERROR_DEGREES / MathHelper.ToDegrees(RAY_STEP);

            from = at.From;
            along = at.Along(ray % at.Width + (float)(radius * Math.Cos(turn)) * error, ray / at.Width + (float)(radius * Math.Sin(turn)) * error);
            return true;
        }

        public void Resolved(int released, float lowest)
        {
            Rounds[^1].Released = released;
            Rounds[^1].Lowest = lowest;
        }

        private int Id(XZLevel cell) => (cell.Level * _sizeZ + cell.Z) * _sizeX + cell.X;

        /// <summary>The cluster as it hangs now: every cell's colour, and the live height of its ball over the line.</summary>
        private void Read(BallsMap map, PhysicsBall[,,] balls, out List<(PhysicsBall, Vector3)> standing)
        {
            if (_neighbours == null) Measure(map.GetStaticBallsArraySize());

            StaticBall[,,] array = map.GetStaticBallsArray();
            standing = new List<(PhysicsBall, Vector3)>();
            Array.Fill(_heights, float.MaxValue);

            for (int level = 0; level < _levels; level++)
                for (int z = 0; z < _sizeZ; z++)
                    for (int x = 0; x < _sizeX; x++)
                    {
                        StaticBall ball = array[x, z, level];
                        int id = Id(new XZLevel(x, z, level));

                        _colours[id] = ball == null ? EMPTY
                            : ball.Kind == BallKind.Transparent ? GLASS
                            : BallKinds.Matchable(ball.Kind) ? (int)ball.Type + 1 : UNMATCHABLE;

                        if (balls[x, z, level] is not PhysicsBall body) continue;

                        Vector3 centre = body.BallReference.Pose.Position.ToXna();
                        standing.Add((body, centre));
                        _heights[id] = centre.Y - ClusterHang.DEATH_Y;
                    }
        }

        private void Measure(XZLevel size)
        {
            (_sizeX, _sizeZ, _levels) = (size.X, size.Z, size.Level);

            int cells = _sizeX * _sizeZ * _levels;
            _neighbours = new int[cells][];
            _signs = new ulong[cells];
            _colours = new int[cells];
            _heights = new float[cells];

            //A number of its own for every cell: the cells that leave, folded together, name the cut
            Random signs = new(1);
            for (int level = 0; level < _levels; level++)
                for (int z = 0; z < _sizeZ; z++)
                    for (int x = 0; x < _sizeX; x++)
                    {
                        XZLevel cell = new(x, z, level);
                        List<int> near = new();
                        foreach (XZLevel neighbour in BallsMap.GetNeighboringCells(cell, size)) near.Add(Id(neighbour));

                        _neighbours[Id(cell)] = near.ToArray();
                        _signs[Id(cell)] = (ulong)signs.NextInt64();
                    }
        }

        /// <summary>
        /// The cluster from one stand: a line of sight every <see cref="RAY_STEP"/> over its outline, the first ball each meets as the
        /// shot's own swept sphere would (<see cref="ShotPlacement.TryFindFirstHit"/>'s closed form, drawn ball by ball into a depth
        /// buffer, since some hundred thousand lines are asked a shot), and the cell the landing rule answers there.
        /// </summary>
        private Outlook Look(int stand, float orbitRadius, BallsMap map, List<(PhysicsBall Ball, Vector3 Centre)> standing,
            Vector3 worldOffset, Vector3 ceilingCentre, int reachTop)
        {
            float bearing = MathHelper.TwoPi * stand / STANDS;
            Vector3 outward = new(MathF.Sin(bearing), 0f, MathF.Cos(bearing));

            Outlook look = new() { From = outward * orbitRadius + Vector3.Up * CannonRig.TrunnionHeightAt(orbitRadius) };

            Vector3 low = standing[0].Centre, high = low;
            foreach ((_, Vector3 centre) in standing) (low, high) = (Vector3.Min(low, centre), Vector3.Max(high, centre));

            look.Forward = Vector3.Normalize((low + high) * 0.5f - look.From);
            look.Right = Vector3.Normalize(Vector3.Cross(look.Forward, Vector3.Up));
            look.Up = Vector3.Cross(look.Right, look.Forward);

            //Every ball's place on the plane the lines are laid out on, and the outline round all of them
            var seen = new List<(PhysicsBall Ball, Vector3 Centre, float U, float V, float Size)>(standing.Count);
            float left = float.MaxValue, right = float.MinValue, bottom = float.MaxValue, top = float.MinValue;

            foreach ((PhysicsBall ball, Vector3 centre) in standing)
            {
                Vector3 to = centre - look.From;
                float depth = Vector3.Dot(to, look.Forward);
                if (depth < REACH * 1.5f) continue;

                float u = Vector3.Dot(to, look.Right) / depth, v = Vector3.Dot(to, look.Up) / depth;
                float size = REACH / depth * (1f + u * u + v * v) * 1.1f;

                seen.Add((ball, centre, u, v, size));
                (left, right) = (MathF.Min(left, u - size), MathF.Max(right, u + size));
                (bottom, top) = (MathF.Min(bottom, v - size), MathF.Max(top, v + size));
            }

            if (seen.Count == 0)
            {
                look.Lands = Array.Empty<int>();
                return look;
            }

            (look.Left, look.Bottom) = (left, bottom);
            look.Width = (int)((right - left) / RAY_STEP) + 1;
            look.Height = (int)((top - bottom) / RAY_STEP) + 1;

            int rays = look.Width * look.Height;
            Vector3[] lines = new Vector3[rays];
            for (int ray = 0; ray < rays; ray++) lines[ray] = look.Along(ray % look.Width, ray / look.Width);

            float[] distance = new float[rays];
            int[] met = new int[rays];
            Array.Fill(distance, float.MaxValue);
            Array.Fill(met, -1);

            for (int i = 0; i < seen.Count; i++)
            {
                (_, Vector3 centre, float u, float v, float size) = seen[i];
                Vector3 to = centre - look.From;

                int lastRow = Math.Min(look.Height - 1, (int)((v + size - bottom) / RAY_STEP));
                int lastColumn = Math.Min(look.Width - 1, (int)((u + size - left) / RAY_STEP));

                for (int row = Math.Max(0, (int)((v - size - bottom) / RAY_STEP)); row <= lastRow; row++)
                    for (int column = Math.Max(0, (int)((u - size - left) / RAY_STEP)); column <= lastColumn; column++)
                    {
                        int ray = row * look.Width + column;
                        float nearest = Vector3.Dot(to, lines[ray]);
                        float aside = to.LengthSquared() - nearest * nearest;
                        if (aside > REACH * REACH) continue;

                        float at = nearest - MathF.Sqrt(REACH * REACH - aside);
                        if (at >= 0f && at < distance[ray]) (distance[ray], met[ray]) = (at, i);
                    }
            }

            look.Lands = new int[rays];
            Array.Fill(look.Lands, -1);

            for (int ray = 0; ray < rays; ray++)
            {
                if (met[ray] < 0 || !InReach(lines[ray], outward)) continue;

                (PhysicsBall ball, Vector3 centre, _, _, _) = seen[met[ray]];
                Vector3 contact = centre + Vector3.Normalize(look.From + lines[ray] * distance[ray] - centre) * BallsConstraintsBuilder.BALL_RADIUS;

                if (ShotPlacement.TrySolveAgainstBall(map, ball, contact, worldOffset, ceilingCentre, out XZLevel cell, out _)
                    && cell.Level <= reachTop)
                    look.Lands[ray] = Id(cell);
            }

            return look;
        }

        /// <summary>Whether the barrel can be laid along a line from a stand that faces the axis: the gun's own clamps.</summary>
        private static bool InReach(Vector3 line, Vector3 outward)
        {
            float elevation = MathF.Asin(MathHelper.Clamp(line.Y, -1f, 1f));
            if (elevation < Cannon.MinElevation || elevation > Cannon.MaxElevation) return false;

            float ahead = -(line.X * outward.X + line.Z * outward.Z), aside = line.X * outward.Z - line.Z * outward.X;
            return MathF.Abs(MathF.Atan2(aside, ahead)) <= Cannon.MaxTraverse;
        }

        /// <summary>Every different cut the loaded colour can make from any stand, each with its best chance and the line that has it.</summary>
        private List<Cut> FindCuts(Outlook[] outlooks, int colour)
        {
            Dictionary<int, ulong> byCell = new();
            Dictionary<ulong, Cut> byName = new();

            for (int stand = 0; stand < STANDS; stand++)
                foreach (int cell in outlooks[stand].Lands)
                {
                    if (cell < 0) continue;

                    if (!byCell.TryGetValue(cell, out ulong name))
                    {
                        Cut cut = CutBy(cell, colour, out name);
                        byCell[cell] = name;
                        if (cut != null) byName.TryAdd(name, cut);
                    }

                    if (name != 0) byName[name].Seen[stand]++;
                }

            foreach ((ulong name, Cut cut) in byName)
                //The two stands that see the most of it: the best chance is at one of them
                foreach (int stand in Enumerable.Range(0, STANDS).OrderByDescending(s => cut.Seen[s]).Take(2))
                {
                    if (cut.Seen[stand] == 0) continue;

                    Outlook look = outlooks[stand];
                    bool[] makes = new bool[look.Lands.Length];
                    for (int ray = 0; ray < makes.Length; ray++) makes[ray] = look.Lands[ray] >= 0 && byCell[look.Lands[ray]] == name;

                    BestChance(makes, look.Width, look.Height, out float chance, out int best);
                    if (chance > cut.Chance) (cut.Chance, cut.Stand, cut.Ray) = (chance, stand, best);
                }

            return byName.Values.Where(c => c.Chance > 0f).ToList();
        }

        /// <summary>
        /// What a ball of <paramref name="colour"/> landing in <paramref name="cell"/> takes: its group, through the glass it colours (#325),
        /// and all that hung by it. Null, and the name 0, where it only sticks.
        /// </summary>
        private Cut CutBy(int cell, int colour, out ulong name)
        {
            name = 0;

            //The patch of glass the ball lands against takes its colour first (#325)
            HashSet<int> glass = Joined(cell, near => _colours[near] == GLASS);
            HashSet<int> group = Joined(cell, near => _colours[near] == colour || glass.Contains(near));

            if (group.Count < BallsConstraintsBuilder.MINIMUM_CLUSTER_SIZE) return null;

            bool[] holds = new bool[_colours.Length];
            Stack<int> edge = new();
            for (int id = _sizeX * _sizeZ * (_levels - 1); id < _colours.Length; id++)
                if (_colours[id] != EMPTY && !group.Contains(id))
                {
                    holds[id] = true;
                    edge.Push(id);
                }

            while (edge.Count > 0)
                foreach (int near in _neighbours[edge.Pop()])
                    if (_colours[near] != EMPTY && !holds[near] && !group.Contains(near))
                    {
                        holds[near] = true;
                        edge.Push(near);
                    }

            Cut cut = new() { LowestLeft = float.MaxValue };
            for (int id = 0; id < _colours.Length; id++)
            {
                if (_colours[id] == EMPTY) continue;

                if (holds[id]) cut.LowestLeft = MathF.Min(cut.LowestLeft, _heights[id]);
                else
                {
                    cut.Dropped++;
                    name ^= _signs[id];
                }
            }

            return cut;
        }

        /// <summary>The cell and everything joined to it through cells that pass.</summary>
        private HashSet<int> Joined(int cell, Predicate<int> passes)
        {
            HashSet<int> found = new() { cell };
            Stack<int> edge = new();
            edge.Push(cell);

            while (edge.Count > 0)
                foreach (int near in _neighbours[edge.Pop()])
                    if (passes(near) && found.Add(near)) edge.Push(near);

            return found;
        }

        /// <summary>Where a hand with this error most likely makes the shot: the lines that make it, blurred by the hand, at their peak.</summary>
        private static void BestChance(bool[] makes, int width, int height, out float chance, out int best)
        {
            int reach = HAND.Length / 2;
            float[] across = new float[makes.Length];

            for (int row = 0; row < height; row++)
                for (int column = 0; column < width; column++)
                {
                    if (!makes[row * width + column]) continue;
                    for (int k = Math.Max(-reach, -column); k <= reach && column + k < width; k++) across[row * width + column + k] += HAND[k + reach];
                }

            chance = 0f;
            best = -1;

            for (int row = 0; row < height; row++)
                for (int column = 0; column < width; column++)
                {
                    float sum = 0f;
                    for (int k = Math.Max(-reach, -row); k <= reach && row + k < height; k++) sum += across[(row + k) * width + column] * HAND[k + reach];
                    if (sum > chance) (chance, best) = (sum, row * width + column);
                }
        }

        /// <summary>A normal curve <see cref="AIM_ERROR_DEGREES"/> wide, sampled every line of sight and summing to one.</summary>
        private static float[] HandKernel()
        {
            float width = AIM_ERROR_DEGREES / MathHelper.ToDegrees(RAY_STEP);
            int reach = (int)MathF.Ceiling(2.6f * width);

            float[] kernel = Enumerable.Range(-reach, 2 * reach + 1).Select(i => MathF.Exp(-i * i / (2f * width * width))).ToArray();
            float sum = kernel.Sum();

            return kernel.Select(k => k / sum).ToArray();
        }

        /// <summary>One of the cuts, each as likely as it is large to the eye.</summary>
        private static Cut PickBySize(List<Cut> cuts, Random random)
        {
            double left = random.NextDouble() * cuts.Sum(c => (long)c.Seen.Sum());

            foreach (Cut cut in cuts)
            {
                left -= cut.Seen.Sum();
                if (left <= 0.0) return cut;
            }

            return cuts[^1];
        }

        /// <summary>Nothing to match: the ball is parked beside its own colour, and as high as it can be.</summary>
        private bool TryParking(Outlook[] outlooks, int colour, Random random, out Outlook at, out int ray)
        {
            (at, ray) = (null, -1);
            int best = -1, equals = 0;

            foreach (Outlook look in outlooks)
                for (int i = 0; i < look.Lands.Length; i++)
                {
                    int cell = look.Lands[i];
                    if (cell < 0) continue;

                    int score = _neighbours[cell].Count(near => _colours[near] == colour) * _levels + cell / (_sizeX * _sizeZ);
                    if (score < best) continue;

                    equals = score > best ? 1 : equals + 1;
                    best = score;
                    if (random.Next(equals) == 0) (at, ray) = (look, i);
                }

            return at != null;
        }
    }
}
