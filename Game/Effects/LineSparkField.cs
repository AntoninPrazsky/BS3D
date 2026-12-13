using Microsoft.Xna.Framework;
using System;

namespace BS3D.Effects
{
    /// <summary>
    /// The sparks the floor's net throws off the cluster it cuts (#1354), without a frame: where they are thrown from, how many,
    /// and where each has flown. <see cref="LineSparks"/> draws them; this is the half a test can hold (LineSparkFieldTests).
    /// <para>
    /// <b>From every ball of the cluster the net goes through, at its own cut, for as long as it is being cut</b>: the session
    /// hands over the cluster's balls in the net each frame (<c>GameplayScreen.WalkCluster</c>) and an empty list throws
    /// nothing. <b>A capped pool, never a shower per ball</b>: <see cref="RATE"/> sparks a second from each ball, never more
    /// than <see cref="MAX_RATE"/> from all of them, so a wide sheet of cluster in the net is a field of sparks and not a solid
    /// glare, and the pool of <see cref="POOL"/> never grows: nothing is allocated on a frame the player is fighting to save
    /// the level on.
    /// </para>
    /// </summary>
    internal sealed class LineSparkField
    {
        /// <summary>
        /// How many sparks can burn at once, all crossings together: <see cref="MAX_RATE"/> times <see cref="LIFETIME"/> with
        /// room to spare. Each is an additive streak and its own draw (<see cref="LineSparks"/>): fifty of them cost
        /// 0.06 ms of the frame on the reference APU, paid only while the net is cutting.
        /// </summary>
        internal const int POOL = 96;

        /// <summary>Sparks a second from one ball the net goes through, in the world's seconds: a steady spit, not a shower.</summary>
        internal const float RATE = 26f;

        /// <summary>
        /// The most sparks a second from every ball in the net together: four balls' worth. A wide sheet of cluster in the net
        /// shares it out, so it throws sparks all along the cut and never a solid sheet of them.
        /// </summary>
        internal const float MAX_RATE = 4f * RATE;

        /// <summary>
        /// How many of the cluster's balls in the net a frame is handed at most (<c>GameplayScreen._netCrossings</c>): far more
        /// than <see cref="MAX_RATE"/> needs to spread its sparks along a wide cut.
        /// </summary>
        internal const int MAX_CROSSINGS = 48;

        /// <summary>
        /// How long a spark lives, in the WORLD's seconds: the sparks are stepped on the line loss's slowed seconds (#1330),
        /// so through the beat each lives about three times as long on the wall's clock, and a freeze of the world (#1358)
        /// holds them where they are.
        /// </summary>
        internal const float LIFETIME = 0.62f;

        /// <summary>
        /// How fast a spark leaves, in world units a second, and how much of that is scattered. A range
        /// rather than a figure: sparks that all leave at one speed land on a circle, which reads as an
        /// explosion's shell rather than as metal being cut.
        /// </summary>
        private const float SPEED_MIN = 9f;
        private const float SPEED_MAX = 26f;

        /// <summary>
        /// The bias in the throw, which is what says <b>cut</b> rather than <b>burst</b>: the net is a
        /// horizontal plane, so what it strikes off flies <b>outward along itself</b>, away from the ball it is cutting, and
        /// is then arced down by gravity. The vertical spread is slightly upward.
        /// <para>
        /// ⚠ Biased <i>downward</i> at first, on the reasoning that a cut sprays and falls, a throw put most of the shower
        /// <i>inside the floor</i> within a tenth of a second (the net is half a unit over the island's stone), where the
        /// opaque scene occludes it. Gravity is what should make a spark fall, not the throw.
        /// </para>
        /// </summary>
        private const float RISE = 0.55f;
        private const float FALL = 0.2f;

        /// <summary>
        /// How far round the ball's own outward line a spark may fly, either way, in radians: sparks leave the cut all round
        /// the ball, mostly away from it, never back through it.
        /// </summary>
        private const float FAN = 1.1f;

        /// <summary>Gravity on a spark, which is heavier than the world's: a spark is a hot chip of nothing and
        /// its arc has to finish inside <see cref="LIFETIME"/>. Not heavier still — at 42 the drop over a
        /// lifetime is eight units, which buries the shower in the stone it was struck off.</summary>
        private const float GRAVITY = 26f;

        /// <summary>
        /// Drag, per second, as the fraction of speed a spark keeps. It is what makes the streaks shorten as
        /// they go, which is most of what reads as "thrown" rather than "fired": without it every spark keeps
        /// its launch length until it vanishes and the shower looks like a firework's rays.
        /// </summary>
        private const float DRAG = 0.22f;

        internal struct Spark
        {
            public Vector3 Position;
            public Vector3 Velocity;
            public float Age;
        }

        //Fixed and reused: the pool never grows, so a cut costs no allocation on a frame the player is busy saving a level on
        private readonly Spark[] _sparks = new Spark[POOL];
        private int _live;

        //Where the next spark looks for a free slot first, so a full pool is walked once round and not from the start
        private int _cursor;

        //Sparks owed by the world's seconds and not yet thrown: the rate runs on fractions of a spark a frame
        private float _owed;

        //Its own stream, so nothing here can disturb a Random the simulation is drawing from
        private readonly Random _random = new(434);

        internal LineSparkField()
        {
            //Every slot burnt out: a default spark is aged 0, which would read as live at the origin
            Clear();
        }

        /// <summary>The pool, burnt-out sparks (<see cref="Spark.Age"/> at or past <see cref="LIFETIME"/>) included.</summary>
        internal ReadOnlySpan<Spark> Sparks => _sparks;

        /// <summary>Whether anything is burning — the gate a caller can skip the whole component on.</summary>
        public bool Active => _live > 0;

        /// <summary>How many sparks are burning now.</summary>
        internal int Live => _live;

        /// <summary>
        /// Throws this frame's sparks from <paramref name="crossings"/>, the cluster's balls the net goes through, and advances
        /// every live spark, all on <paramref name="elapsedSeconds"/> of the world's (#1330): the session feeds the line loss's
        /// slowed seconds, and holds the call under a frozen world (#1358), so a pause holds the sparks too. An empty list
        /// throws nothing, and the sparks already flying burn out.
        /// </summary>
        /// <param name="elapsedSeconds">The world's seconds this frame.</param>
        /// <param name="crossings">The centres of the cluster's balls the net is cutting, at most <see cref="MAX_CROSSINGS"/>.</param>
        /// <param name="netY">The net's plane.</param>
        public void Update(float elapsedSeconds, ReadOnlySpan<Vector3> crossings, float netY)
        {
            Advance(elapsedSeconds);

            //After the flight, so a spark thrown inside this frame is aged and moved by its own part of it and not the whole
            Emit(elapsedSeconds, crossings, netY);
        }

        private void Advance(float elapsedSeconds)
        {
            if (_live == 0) return;

            int live = 0;

            for (int i = 0; i < POOL; i++)
            {
                ref Spark spark = ref _sparks[i];
                if (spark.Age >= LIFETIME) continue;

                spark.Age += elapsedSeconds;

                //Drag as a per-second fraction kept, so the decay is the same on a fast machine and a slow one
                spark.Velocity *= MathF.Pow(DRAG, elapsedSeconds);
                spark.Velocity.Y -= GRAVITY * elapsedSeconds;
                spark.Position += spark.Velocity * elapsedSeconds;

                if (spark.Age < LIFETIME) live++;
            }

            _live = live;
        }

        /// <summary>
        /// The sparks the world's seconds owe: <see cref="RATE"/> a second a ball, <see cref="MAX_RATE"/> at most, each from a
        /// ball picked at random among <paramref name="crossings"/>. A spark leaves the cut, on the net's plane where the
        /// beams meet the ball's surface, and flies outward from the ball along the net (<see cref="FAN"/>).
        /// </summary>
        private void Emit(float elapsedSeconds, ReadOnlySpan<Vector3> crossings, float netY)
        {
            if (crossings.IsEmpty || elapsedSeconds <= 0f)
            {
                if (crossings.IsEmpty) _owed = 0f;
                return;
            }

            _owed += MathF.Min(crossings.Length * RATE, MAX_RATE) * elapsedSeconds;

            for (; _owed >= 1f; _owed -= 1f)
            {
                Vector3 ball = crossings[_random.Next(crossings.Length)];

                //The cut is the circle the net's plane makes through the ball: its radius from how far the centre is off the plane
                float off = ball.Y - netY;
                float cut = MathF.Sqrt(MathF.Max(0f, RADIUS * RADIUS - off * off));

                float around = (float)_random.NextDouble() * MathHelper.TwoPi;
                Vector3 outward = new(MathF.Cos(around), 0f, MathF.Sin(around));

                float fan = around + ((float)_random.NextDouble() * 2f - 1f) * FAN;
                float vertical = (float)_random.NextDouble() * (RISE + FALL) - FALL;
                Vector3 direction = Vector3.Normalize(new Vector3(MathF.Cos(fan), vertical, MathF.Sin(fan)));
                float speed = MathHelper.Lerp(SPEED_MIN, SPEED_MAX, (float)_random.NextDouble());

                if (!TryFreeSlot(out int slot)) { _owed = 0f; return; }   //a full pool throws nothing more this frame

                //Thrown at some point inside the frame, so a frame's sparks are not one ring at the cut
                float age = (float)_random.NextDouble() * MathF.Min(elapsedSeconds, LIFETIME);
                Vector3 velocity = direction * speed;

                _sparks[slot] = new Spark
                {
                    Position = new Vector3(ball.X, netY, ball.Z) + outward * cut + velocity * age,
                    Velocity = velocity,
                    Age = age,
                };
                _live++;
            }
        }

        //A ball's radius, the cut's size: the net goes through the cluster's balls, all of one size
        private const float RADIUS = 0.5f;

        private bool TryFreeSlot(out int slot)
        {
            for (int i = 0; i < POOL; i++)
            {
                slot = (_cursor + i) % POOL;
                if (_sparks[slot].Age >= LIFETIME) { _cursor = (slot + 1) % POOL; return true; }
            }

            slot = -1;
            return false;
        }

        /// <summary>Puts the sparks out — a level torn down mid-cinematic must not leave sparks burning into
        /// the next one, which is the ghost every effect that outlives its session becomes.</summary>
        public void Clear()
        {
            for (int i = 0; i < POOL; i++) _sparks[i].Age = LIFETIME;
            _live = 0;
            _owed = 0f;
        }
    }
}
