using Microsoft.Xna.Framework;
using System;

namespace BS3D.Effects
{
    /// <summary>
    /// Where the floor's net changes colour, and how much (#1355), without a frame: <b>blue for a released ball falling
    /// through it</b> (the owner: "this passage is fine"), <b>hotter round the cluster it is cutting</b>, and red, with its
    /// sparks and its sound, the attached cluster's alone. <see cref="LaserGrid"/> hands what this works out to
    /// <c>LaserGrid.fx</c>: one array of spots (<see cref="Spots"/>) and one light for the whole net (<see cref="Cool"/>).
    /// <para>
    /// <b>A dark net lights up, the whole of it, in blue</b> for a falling ball (the owner: a player who notices it at least
    /// learns where the net is), as the nearest ball comes within <see cref="APPROACH"/> of it and back as it falls away down
    /// the funnel. <b>A net already lit red turns blue only round each falling ball</b>; the rest stays red. And round each
    /// of the cluster's balls it cuts it burns <b>hotter</b>, orange to yellow-white (the owner's "a hotter shade").
    /// </para>
    /// <para>
    /// <b>A spot</b> is a ball's centre and a weight: positive for a ball of the cluster the net cuts (how deep the plane goes
    /// into it), negative for a released ball falling through (how near it is). The shader tints the beams within its reach
    /// of the centre, so the tint follows the ball in three dimensions as it comes and goes. At most
    /// <see cref="MAX_SPOTS"/>, one GL uniform array (a GL shader may index only one, GamePi and GameAndroid): the cut takes up
    /// to <see cref="MAX_CUT_SPOTS"/>, spread over a wide sheet in the net, and the falling balls the rest, spread in the
    /// same way over the <see cref="MAX_FALLING_KEPT"/> nearest the net, so a whole block falling through is tinted round
    /// its whole width and not at one corner.
    /// </para>
    /// </summary>
    internal sealed class LaserNetSpots
    {
        /// <summary>The spots <c>LaserGrid.fx</c> reads (its <c>Spots</c> array; ShaderConstantAgreementTests holds the two equal).</summary>
        internal const int MAX_SPOTS = 12;

        /// <summary>
        /// Of them, at most this many for the cluster's cut: a wide sheet in the net is sampled at points spread across it, so
        /// the hot shade is seen all along the cut and the falling balls still have the rest.
        /// </summary>
        internal const int MAX_CUT_SPOTS = 8;

        /// <summary>
        /// How far beyond its surface a falling ball begins to light the net, over it and under it, in world units: a ball
        /// falling at the speed a release reaches by the net crosses it in about a third of a second, so the light comes up
        /// and goes down over about that each side of the passage.
        /// </summary>
        internal const float APPROACH = 3f;

        /// <summary>
        /// How lit the red net has to be to count as lit, the alarm's own floor (<c>LaserGrid.PULSE_FLOOR</c>): over it a
        /// falling ball tints only round itself, under it the whole net takes the blue, in proportion.
        /// </summary>
        internal const float RED_LIT = 0.35f;

        /// <summary>How many of the released balls nearest the net a frame keeps to spread the blue spots over.</summary>
        internal const int MAX_FALLING_KEPT = 48;

        //A ball's radius: the net cuts a ball whose centre is within it of the plane
        private const float RADIUS = 0.5f;

        //How deep into a ball the plane has to go before its spot is whole: the outer quarter of the radius brings it up, so a
        //ball entering the net does not light its spot at a step
        private const float CUT_RAMP = 0.25f;

        private readonly Vector4[] _spots = new Vector4[MAX_SPOTS];

        //The falling balls kept so far this frame, nearest the net first: their centres and how near
        private readonly Vector3[] _fallingAt = new Vector3[MAX_FALLING_KEPT];
        private readonly float[] _fallingNear = new float[MAX_FALLING_KEPT];
        private int _fallingCount;

        //How many falling balls in the net's own band (all of them equally near, 1) this frame has met
        private int _inBand;
        private float _nearest;

        private float _netY, _cornerX, _cornerZ;

        /// <summary>The spots for <c>LaserGrid.fx</c>, the unused ones at weight 0. The array is the one handed to the effect.</summary>
        internal Vector4[] Spots => _spots;

        /// <summary>
        /// The whole net's blue light, 0 to 1: the nearest falling ball's approach (<see cref="APPROACH"/>), on a net the red
        /// does not light (<see cref="RED_LIT"/>). Also what the emitters' lenses glow blue with.
        /// </summary>
        internal float Cool { get; private set; }

        /// <summary>
        /// Starts a frame's spots for a net on the plane <paramref name="netY"/> whose outermost beams stand at
        /// <paramref name="cornerX"/> and <paramref name="cornerZ"/> about the field's centre (<c>LaserGrid.Fit</c>).
        /// </summary>
        internal void Begin(float netY, float cornerX, float cornerZ)
        {
            _netY = netY;
            _cornerX = cornerX;
            _cornerZ = cornerZ;
            _fallingCount = _inBand = 0;
            _nearest = 0f;
            Array.Clear(_spots);
        }

        /// <summary>
        /// A released ball at <paramref name="at"/>: kept if it is over the net's rectangle and within <see cref="APPROACH"/>
        /// of its plane, and among the nearest the spots have room for.
        /// </summary>
        internal void AddFalling(Vector3 at)
        {
            if (MathF.Abs(at.X) > _cornerX + RADIUS || MathF.Abs(at.Z) > _cornerZ + RADIUS) return;

            float near = 1f - Math.Clamp((MathF.Abs(at.Y - _netY) - RADIUS) / APPROACH, 0f, 1f);
            if (near <= 0f) return;

            _nearest = MathF.Max(_nearest, near);

            //Every ball in the net's own band is as near as can be (1), so once they fill the kept the rest of them are an even
            //draw over them all, not the first the list met: a layer of a big release falling through is tinted across its width
            //(review pass 25, #400)
            if (near >= 1f)
            {
                _inBand++;
                if (_fallingCount == MAX_FALLING_KEPT && _fallingNear[MAX_FALLING_KEPT - 1] >= 1f)
                {
                    int pick = EvenSample.Slot(_inBand, MAX_FALLING_KEPT);
                    if (pick >= 0) _fallingAt[pick] = at;
                    return;
                }
            }

            //Insertion into the few kept, nearest first; a ball nearer than none of them, with no room left, is dropped
            int slot = _fallingCount;
            if (slot == MAX_FALLING_KEPT)
            {
                if (near <= _fallingNear[MAX_FALLING_KEPT - 1]) return;
                slot = MAX_FALLING_KEPT - 1;
            }
            else _fallingCount++;

            while (slot > 0 && _fallingNear[slot - 1] < near)
            {
                _fallingAt[slot] = _fallingAt[slot - 1];
                _fallingNear[slot] = _fallingNear[slot - 1];
                slot--;
            }

            _fallingAt[slot] = at;
            _fallingNear[slot] = near;
        }

        /// <summary>
        /// Ends the frame: the cluster's balls the net cuts (<paramref name="cuts"/>, <c>GameplayScreen._netCrossings</c>) take
        /// up to <see cref="MAX_CUT_SPOTS"/>, spread over them, and the falling balls kept the rest; <see cref="Cool"/> is the
        /// whole net's blue under <paramref name="redLight"/>, the light the red net burns at now.
        /// </summary>
        internal void End(ReadOnlySpan<Vector3> cuts, float redLight)
        {
            int used = 0;

            for (int k = Math.Min(cuts.Length, MAX_CUT_SPOTS); k > 0; k--)
            {
                Vector3 ball = cuts[Farthest(cuts, 0, used)];
                float depth = Math.Clamp((RADIUS - MathF.Abs(ball.Y - _netY)) / CUT_RAMP, 0f, 1f);
                _spots[used++] = new Vector4(ball, depth);
            }

            //The falling balls' spots after the cut's, spread over the kept the same way; each carries how near it is
            int first = used;
            for (int k = Math.Min(_fallingCount, MAX_SPOTS - used); k > 0; k--)
            {
                int pick = Farthest(_fallingAt.AsSpan(0, _fallingCount), first, used);
                _spots[used++] = new Vector4(_fallingAt[pick], -_fallingNear[pick]);
            }

            Cool = _nearest * (1f - Math.Clamp(redLight / RED_LIT, 0f, 1f));
        }

        /// <summary>
        /// Of <paramref name="balls"/>, the one farthest from every spot taken in <c>[from, to)</c>, the first when none is
        /// taken yet: spread sampling, so a wide sheet or block is covered across its whole width and not along one row.
        /// </summary>
        private int Farthest(ReadOnlySpan<Vector3> balls, int from, int to)
        {
            int best = 0;
            float bestDistance = -1f;

            for (int i = 0; i < balls.Length; i++)
            {
                float nearestTaken = float.MaxValue;
                for (int j = from; j < to; j++)
                    nearestTaken = MathF.Min(nearestTaken, Vector3.DistanceSquared(balls[i], new Vector3(_spots[j].X, _spots[j].Y, _spots[j].Z)));

                if (nearestTaken > bestDistance)
                {
                    bestDistance = nearestTaken;
                    best = i;
                }
            }

            return best;
        }
    }
}
