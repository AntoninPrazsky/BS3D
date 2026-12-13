using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using Prazsky.BS3D.Physics;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;
using XVector3 = Microsoft.Xna.Framework.Vector3;

namespace BS3D.Tests
{
    /// <summary>What one shot of the rig did, set against what the landing preview promised it (#696).</summary>
    internal enum ShotOutcome
    {
        /// <summary>It stuck in the cell the ghost showed.</summary>
        SameCell,

        /// <summary>It stuck, in another cell than the ghost's.</summary>
        OtherCell,

        /// <summary>The ghost showed a cell and the shot never stuck: it was refused, or flew on to the stone.</summary>
        Missed,

        /// <summary>The shot had not resolved when the run ended (rolling, wedged).</summary>
        Unresolved,

        /// <summary>The ghost showed nothing, so there is nothing to compare: the aim was off the cluster.</summary>
        NoGhost,
    }

    /// <summary>
    /// One shot: the aim, the cell the ghost promised and the one it landed in, and how far the simulated flight stood
    /// from the preview's integration at its worst step before the landing.
    /// </summary>
    internal readonly record struct ShotResult(ShotOutcome Outcome, XZLevel? Promised, XZLevel? Landed, float GlanceOffset,
        int Steps, float FlightDeviation);

    /// <summary>
    /// A real level hung in the real simulation with the Game's own contact handler on it, and shots fired the way the
    /// Game fires them (<c>SHOOT_SPEED</c> 200, one 1/120 s step at a time, the handler's contact work inside the step),
    /// each compared with what the landing preview said before it left (#696). The instrument the issue's own
    /// <c>logshots</c> runs were: <c>logshots</c> prints one line per shot from a window, this does the same over
    /// hundreds of shots with no window, so a change to how a shot is handled can be measured rather than judged.
    /// <para>
    /// <b>The preview is asked exactly as the Game asks it</b> (<see cref="ShotPlacement.TryFindFirstHitCurved"/> with the
    /// world's gravity, then <see cref="ShotPlacement.TrySolveAgainstBall"/>, <c>GameplayScreen.Draw</c>), from the
    /// barrel's line, and a shot is fired from there the moment after.
    /// </para>
    /// </summary>
    internal sealed class ShotRig : IDisposable
    {
        /// <summary>
        /// The Game's <c>SHOOT_SPEED</c>, 200, or <c>BS3D_SHOT_SPEED</c> when it is set: the measurement asked at a slower shot,
        /// the Game's <c>shotspeed=</c> trial (#1007). Every shot the rig fires takes it, so set it only for the report
        /// (<c>BS3D_SHOT_RIG</c>); CI sets neither.
        /// </summary>
        public static readonly float SHOOT_SPEED =
            float.TryParse(Environment.GetEnvironmentVariable("BS3D_SHOT_SPEED"), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out float speed) && speed > 0f ? speed : 200f;

        private const int MAX_STEPS = 360;

        private readonly HungLevel _hung;
        private readonly BallContactEventHandler _handler;
        private readonly List<PhysicsBall> _shots = new();
        private readonly List<PhysicsBall> _falling = new();
        private XZLevel? _landed;
        private BallLanding? _landing;
        private bool _spent;
        private Crates _crates;

        public HungLevel Hung => _hung;

        /// <summary>The shots in the world, the very list the handler holds: what a test hands the scenery's hold (#1343).</summary>
        public List<PhysicsBall> Shots => _shots;

        /// <summary>The Game's own contact handler on this level: what a test sets its push on (#1192).</summary>
        public BallContactEventHandler Handler => _handler;

        /// <summary>
        /// The scene's colliders in this world, when a test has built them and wants the roof's rule kept (#1344): asked
        /// after every step which shots they stopped, as the Game asks (<see cref="SceneColliders.DecideStruck"/>), and a
        /// shot they name is spent. Null by default: the shot is then the handler's alone.
        /// </summary>
        public SceneColliders Scenery { get; set; }

        /// <summary>
        /// Whether each shot carries its ghost's promise (<see cref="PhysicsBall.PromisedCell"/>), as the Game's do (#1192).
        /// False by default: the landing is then the shared solve's alone, which is what <see cref="ShotAgreementTests"/>
        /// guard (#696), and a promise that overrode a broken solve would hide it there.
        /// </summary>
        public bool StampsPromise { get; set; }

        /// <summary>
        /// Whether the ghost leads a moving cluster (<see cref="ShotPlacement.TryFindFirstHitCurved"/>'s <c>lead</c>), as the
        /// Game's does (#1192). False by default, for <see cref="StampsPromise"/>'s reason.
        /// </summary>
        public bool Leads { get; set; }

        /// <summary>The last shot's landing as the handler reported it, or null when it did not land (#767: a cutter's
        /// <see cref="BallLanding.ShotDirection"/>).</summary>
        public BallLanding? LastLanding => _landing;

        /// <param name="levelFile">A file of <c>Game/Levels</c>.</param>
        /// <param name="settleSeconds">How long the level hangs before anything is fired at it: a level is long settled by the
        /// time a player fires, and a cluster still sagging is a moving target no ghost can promise.</param>
        /// <param name="workerThreads">The world's worker threads (<see cref="HungLevel"/>): 1 for a rig compared with its twin.</param>
        public ShotRig(string levelFile, float settleSeconds = 1.5f, int workerThreads = 0)
            : this(HungLevel.FromLevelFile(LevelPath(levelFile), workerThreads: workerThreads), settleSeconds)
        {
        }

        /// <summary>A rig on a level already hung, for a map a test has changed before hanging it (#1316: kinds no shipped
        /// level carries). The rig owns it from here and disposes it.</summary>
        public ShotRig(HungLevel hung, float settleSeconds = 1.5f)
        {
            _hung = hung;
            _hung.Run(settleSeconds);

            KinematicBody ceiling = new(_hung.Ceiling, _hung.Ceiling.Handle);
            _handler = new BallContactEventHandler(_hung.World.Simulation, _hung.World.Events, ceiling, _hung.Map, _hung.Balls,
                _shots, _falling, _hung.WorldOffset);
            _handler.BallLanded += landing =>
            {
                _landed = landing.Cell;
                _landing = landing;
            };
            _handler.ShotSpent += () => _spent = true;
        }

        /// <summary>
        /// Stands a crate beside the level (#257), and makes the world bank shots off it as the Game does: the crates' own
        /// reflection, run in the step before the integrator (<see cref="Crates.BounceShots"/>), and the preview asked about them.
        /// </summary>
        public void AddCrate(System.Numerics.Vector3 centre, System.Numerics.Vector3 halfSize)
        {
            _crates ??= new Crates();
            _crates.Add(new Crates.Crate(centre, halfSize));
            _crates.AddStatics(_hung.World.Simulation, _hung.World.Events);

            _hung.World.PerStepForces = dt => _crates.BounceShots(_shots, _hung.World.Events, dt, Constants.EARTH_GRAVITY, _hung.Balls, null);
        }

        /// <summary>Fires one shot from <paramref name="muzzle"/> at <paramref name="target"/> (a point in world space) and plays it out.</summary>
        /// <param name="glance">Only carried into the result, for the report.</param>
        /// <param name="type">The ball's colour. One no level uses by default, so a landing completes no group and the structure
        /// stays as it was.</param>
        /// <param name="kind">What the round is: a <see cref="BallKind.Cutter"/> severs the storey it strikes instead of sticking.</param>
        /// <param name="withoutGhost">Fire even when the preview finds no ball to land against, as a player may (#1316: a
        /// shot at the ceiling's glass). Such a shot that lands comes back <see cref="ShotOutcome.OtherCell"/>.</param>
        public ShotResult Fire(XVector3 muzzle, XVector3 target, float glance, BallType type = BallType.Type13,
            BallKind kind = BallKind.Normal, bool withoutGhost = false)
        {
            XVector3 aim = XVector3.Normalize(target - muzzle);
            XVector3 velocity = aim * SHOOT_SPEED;

            XZLevel? promised = null;
            PhysicsBall promisedAgainst = null;
            if (ShotPlacement.TryFindFirstHitCurved(_hung.Balls, muzzle, velocity, 2f * BallsConstraintsBuilder.BALL_RADIUS, null,
                    out PhysicsBall hit, out XVector3 contact, null, _crates, worldGravity: true, lead: Leads)
                && ShotPlacement.TrySolveAgainstBall(_hung.Map, hit, contact, _hung.WorldOffset,
                    _hung.Ceiling.Pose.Position.ToXna(), out XZLevel cell, out _))
            {
                promised = cell;
                promisedAgainst = hit;
            }

            if (promised == null && !withoutGhost) return new ShotResult(ShotOutcome.NoGhost, null, null, glance, 0, 0f);

            _landed = null;
            _landing = null;
            _spent = false;

            PhysicsBall shot = new() { Type = type, Kind = kind, BallReference = _hung.World.AddShotBall(muzzle.ToNumerics(), velocity.ToNumerics(), _handler) };

            //And the promise, as the Game stamps it on every shot that leaves with a ghost (#1192)
            if (StampsPromise && kind != BallKind.Cutter && promised != null)
            {
                shot.PromisedCell = promised;
                shot.PromisedAgainst = promisedAgainst;
            }

            _shots.Add(shot);

            //The preview's own integration of the flight, step by step: semi-implicit Euler at the simulation's step with
            //the world's gravity, which is what ShotPlacement steps through. The shot's distance from it is what the ghost's
            //honesty rests on
            XVector3 euler = muzzle, eulerVelocity = velocity;
            float deviation = 0f;

            int steps = 0;
            for (; steps < MAX_STEPS; steps++)
            {
                _hung.World.Step(HungLevel.TIMESTEP, () => _handler.ProcessQueuedContacts());
                if (Scenery != null && Scenery.DecideStruck(_hung.World) > 0) _spent = true;
                if (_landed != null || _spent) { steps++; break; }

                if (_crates != null) continue;   //a banked flight is not a single Euler line

                eulerVelocity.Y += Constants.EARTH_GRAVITY * HungLevel.TIMESTEP;
                euler += eulerVelocity * HungLevel.TIMESTEP;
                deviation = MathF.Max(deviation, (shot.BallReference.Pose.Position.ToXna() - euler).Length());
            }

            if (_landed == null && !_spent)
            {
                if (_hung.World.Events.IsListener(shot.BallReference.CollidableReference)) _hung.World.Events.Unregister(shot.BallReference.CollidableReference);
                _shots.Remove(shot);
                _hung.World.Simulation.Bodies.Remove(shot.BallReference.Handle);
                return new ShotResult(ShotOutcome.Unresolved, promised, null, glance, steps, deviation);
            }

            if (_landed == null)
            {
                _shots.Remove(shot);
                if (_hung.World.Simulation.Bodies.BodyExists(shot.BallReference.Handle)) _hung.World.RetireBall(shot.BallReference);
                return new ShotResult(ShotOutcome.Missed, promised, null, glance, steps, deviation);
            }

            return new ShotResult(promised != null && _landed.Value.Equals(promised.Value) ? ShotOutcome.SameCell : ShotOutcome.OtherCell, promised, _landed,
                glance, steps, deviation);
        }

        public void Dispose() => _hung.Dispose();

        public static string LevelPath(string file) => Repository.Find("Game", "Levels", file);
    }
}
