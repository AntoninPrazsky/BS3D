using BepuPhysics;
using Prazsky.BS3D;
using Prazsky.BS3D.GameObjects;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using Prazsky.BS3D.Levels;
using Prazsky.BS3D.Physics;
using Prazsky.Core.Render;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using Xunit.Abstractions;
using Vec3 = System.Numerics.Vector3;
using XVec3 = Microsoft.Xna.Framework.Vector3;

namespace BS3D.Tests
{
    /// <summary>
    /// The owner's rule of 2026-12-25 (#1441): a ball that has once left the island's area never attaches to the cluster, it is a
    /// miss. <see cref="IslandArea"/> says where the area ends; these hold its bounds, that a shot decided there lands on nothing it
    /// meets afterwards, that both of the session's doors ask it, and that <b>no shot that would have landed is taken by it</b>:
    /// shots fired through the real simulation with the area only watching. The third side of the rule, a shot spent by what it
    /// touches, is held where the solids are (<c>SceneSolidsTests.AShotStoppedUnderARoofIsSpentThere</c>,
    /// <c>SceneCollidersTests.AShotThatComesDownBesideTheIslandIsSpentByTheGround</c>) and once more here for the island's stone.
    /// </summary>
    public class IslandAreaTests(ITestOutputHelper output)
    {
        /// <summary>The two bounds, each asking which way the ball flies: at a glass whose centre stands at 6, so its upper face at 6.5.</summary>
        [Theory]
        //Inside: in front of the cluster, beside the glass going up, just under the top bound
        [InlineData(0f, -6f, 17f, 0f, 100f, -170f, false)]
        [InlineData(12f, 6f, 0f, 30f, 190f, 0f, false)]
        [InlineData(12f, 9.4f, 0f, 30f, 190f, 0f, false)]
        //Over the glass and rising: left, wherever over it, out past the radius and flying in too
        [InlineData(12f, 9.6f, 0f, 30f, 190f, 0f, true)]
        [InlineData(0f, 9.6f, 0f, -30f, 190f, 0f, true)]
        [InlineData(31f, 9.6f, 0f, -30f, 190f, 0f, true)]
        //Over it and coming down, as a ball falling back from a roof does: it is not leaving, and was decided on its way up
        [InlineData(12f, 9.6f, 0f, 0f, -20f, 0f, false)]
        //Out past the radius: left flying outward, not flying in, which a big field's gun fires from out there
        [InlineData(29.1f, 0f, 0f, 190f, 30f, 0f, true)]
        [InlineData(0f, 0f, -29.1f, 0f, 30f, -190f, true)]
        [InlineData(31f, -5f, 0f, -190f, 30f, 0f, false)]
        [InlineData(28.9f, 0f, 0f, 190f, 30f, 0f, false)]
        public void TheAreaEndsPastTheIslandAndOverTheGlass(float x, float y, float z, float vx, float vy, float vz, bool left)
        {
            Assert.Equal(29f, IslandArea.RADIUS);
            Assert.Equal(left, IslandArea.HasLeft(new Vec3(x, y, z), new Vec3(vx, vy, vz), 6f));
        }

        /// <summary>The glass comes down over a level and the top bound with it: the same ball is inside under a glass at 6 and out over one at 2.</summary>
        [Fact]
        public void TheTopBoundComesDownWithTheGlass()
        {
            Vec3 at = new(12f, 7f, 0f), up = new(30f, 190f, 0f);
            Assert.False(IslandArea.HasLeft(at, up, 6f));
            Assert.True(IslandArea.HasLeft(at, up, 2f));
        }

        /// <summary>
        /// A gravity ball bends a shot that flies within its range (#332), and the top bound stands out of every one's reach: the
        /// highest a ball hangs is a radius under the glass, a ball's radius and the plate's thickness under its upper face.
        /// </summary>
        [Fact]
        public void NoWellReachesOverTheTopBound()
        {
            float deepest = CeilingPlate.THICKNESS + BallsConstraintsBuilder.BALL_RADIUS + IslandArea.OVER_GLASS;
            Assert.True(deepest > GravityWells.RANGE, $"a gravity ball under the glass pulls {GravityWells.RANGE} out and the bound stands {deepest} over it");
        }

        /// <summary>
        /// A shot up past the glass is decided a miss as it goes over the top, well inside the radius, and from there it lands on
        /// nothing: brought back and flown straight at a hanging ball, it is met as a body and never as a shot. The failing branch is
        /// flown every run: the same ball brought back undecided, as it was before the rule, sticks to the cluster.
        /// </summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void AShotThatHasBeenOverTheGlassNeverLands(bool decided)
        {
            using ShotRig rig = new("Pennant.json");
            PhysicsWorld world = rig.Hung.World;

            XVec3 muzzle = new(15f, -5f, 0f);
            float up = 78f * MathF.PI / 180f;
            Vec3 velocity = new Vec3(MathF.Cos(up) * 0.3f, MathF.Sin(up), MathF.Cos(up)) * ShotRig.SHOOT_SPEED;
            PhysicsBall shot = new() { Type = BallType.Type13, BallReference = world.AddShotBall(muzzle.ToNumerics(), velocity, rig.Handler) };
            rig.Shots.Add(shot);

            int steps = 0;
            while (!IslandArea.HasLeft(shot.BallReference.Pose.Position, shot.BallReference.Velocity.Linear, rig.Hung.Ceiling.Pose.Position.Y))
            {
                world.Step(HungLevel.TIMESTEP, () => rig.Handler.ProcessQueuedContacts());
                Assert.True(++steps < 60, "a shot up past the glass had not left the area half a second on");
            }

            Vec3 left = shot.BallReference.Pose.Position;
            Assert.True(left.X * left.X + left.Z * left.Z < 20f * 20f, $"it left past the radius and not over the top, at {left}");
            Assert.True(world.Events.IsListener(shot.BallReference.CollidableReference), "nothing had decided it before the top bound");
            if (decided) Assert.True(world.DecideMiss(shot.BallReference));

            //Back under the glass, from the gun's side of the lowest ball and straight at it
            PhysicsBall target = rig.Hung.Balls.Cast<PhysicsBall>().Where(ball => ball != null).MinBy(ball => ball.BallReference.Pose.Position.Y);
            Vec3 at = target.BallReference.Pose.Position;
            Vec3 from = at + new Vec3(0f, -4f, 6f);
            shot.BallReference.Pose.Position = from;
            shot.BallReference.Velocity.Linear = Vec3.Normalize(at - from) * 60f;

            for (int i = 0; i < 60 && rig.LastLanding == null; i++) world.Step(HungLevel.TIMESTEP, () => rig.Handler.ProcessQueuedContacts());

            if (decided)
            {
                Assert.True(rig.LastLanding == null, "a shot decided over the top landed on the cluster");
                Assert.False(world.RetireBall(shot.BallReference), "and it is not counted a second time");
            }
            else Assert.True(rig.LastLanding != null, "the ball flown back at the cluster met nothing: the check above sees nothing");
        }

        /// <summary>
        /// The first side, kept: a shot that touches the island's stone is spent there, inside both bounds. And one off the glass's
        /// underside is not (#432): it is still a shot, inside the area, that may land on a ball.
        /// </summary>
        [Fact]
        public void AShotOnTheStoneIsSpentAndOneOffTheGlassIsNot()
        {
            using ShotRig rig = new("Pennant.json");
            PhysicsWorld world = rig.Hung.World;
            FunnelPhysics.Build(world.Simulation, world.BufferPool, ArenaIsland.TOP_Y, ArenaIsland.FUNNEL_BOTTOM_Y, ArenaIsland.FUNNEL_TOP_RADIUS,
                ArenaIsland.FUNNEL_HOLE_RADIUS, ArenaIsland.FLOOR_RADIUS, ArenaIsland.DISH_DEPTH, ArenaIsland.FUNNEL_SEGMENTS);

            int spent = 0;
            rig.Handler.ShotSpent += () => spent++;
            BodyReference glass = rig.Hung.Ceiling;

            (bool Left, bool Listening) Fly(Vec3 from, Vec3 velocity, int steps)
            {
                PhysicsBall shot = new() { Type = BallType.Type13, BallReference = world.AddShotBall(from, velocity, rig.Handler) };
                rig.Shots.Add(shot);
                bool left = false;
                for (int i = 0; i < steps; i++)
                {
                    world.Step(HungLevel.TIMESTEP, () => rig.Handler.ProcessQueuedContacts());
                    left |= IslandArea.HasLeft(shot.BallReference.Pose.Position, shot.BallReference.Velocity.Linear, glass.Pose.Position.Y);
                }

                bool listening = world.Events.IsListener(shot.BallReference.CollidableReference);
                rig.Shots.Remove(shot);
                world.RetireBall(shot.BallReference);
                return (left, listening);
            }

            //Down onto the stone ring in front of the gun
            Assert.Equal((false, false), Fly(new Vec3(19f, -5f, 0f), new Vec3(0f, -100f, 0f), 12));
            Assert.Equal(1, spent);

            //Straight up at the plate's corner, clear of the pennant, which the glass sends back down
            float corner = CeilingPlate.FootprintFor(rig.Hung.Map.StageSizeX) * 0.5f - 0.6f;
            Vec3 under = new(corner, glass.Pose.Position.Y - 4f, CeilingPlate.FootprintFor(rig.Hung.Map.StageSizeZ) * 0.5f - 0.6f);
            Assert.True(rig.Hung.Balls.Cast<PhysicsBall>().Where(ball => ball != null)
                .All(ball => Vec3.Distance(ball.BallReference.Pose.Position with { Y = 0f }, under with { Y = 0f }) > 1.2f), "a ball hangs over the corner");
            Assert.Equal((false, true), Fly(under, new Vec3(0f, 100f, 0f), 8));
            Assert.Equal(1, spent);
            Assert.True(rig.LastLanding == null);
        }

        /// <summary>
        /// Under the two roofs a shot goes over the top before it can reach them: fired up from the gun's ring past the cluster in
        /// the big top and in the cavern, every shot has left the area when the roof stops it, so it is decided there with the
        /// roof standing or not, and the roof only brings a dead ball back.
        /// </summary>
        [Theory]
        [InlineData("circus")]
        [InlineData("cavern")]
        public void AShotIsOverTheTopBeforeItMeetsARoof(string scene)
        {
            using ShotRig rig = new("Pennant.json");
            SceneSolids solids = scene == "circus" ? SceneSolids.Circus(new CircusSceneConfig()) : CavernSolids.Build(new CavernChamber(new CavernSceneConfig(), 0));
            SceneColliders colliders = SceneColliders.Build(rig.Hung.World.Simulation, rig.Hung.World.BufferPool, solids);
            colliders.BuildRest();
            rig.Hung.World.PerStepForces = dt => colliders.Hold(rig.Shots, dt);

            int stopped = 0;
            for (int b = 0; b < 8; b++)
                foreach (float up in new[] { 55f, 68f, 80f })
                {
                    float bearing = (b + 0.3f) / 8f * MathF.Tau, e = up * MathF.PI / 180f;
                    Vec3 radial = new(MathF.Cos(bearing), 0f, MathF.Sin(bearing)), aside = new(-radial.Z, 0f, radial.X);
                    PhysicsBall shot = new()
                    {
                        Type = BallType.Type13,
                        BallReference = rig.Hung.World.AddShotBall(radial * 18f + new Vec3(0f, -6.5f, 0f),
                            (aside * MathF.Cos(e) + Vec3.UnitY * MathF.Sin(e)) * ShotRig.SHOOT_SPEED, rig.Handler),
                    };
                    rig.Shots.Add(shot);

                    bool left = false;
                    for (int i = 0; i < 240; i++)
                    {
                        rig.Hung.World.Step(HungLevel.TIMESTEP, () => rig.Handler.ProcessQueuedContacts());
                        bool struck = colliders.DecideStruck(rig.Hung.World) > 0 || !rig.Hung.World.Events.IsListener(shot.BallReference.CollidableReference);
                        if (struck)
                        {
                            Assert.True(left, $"{scene}: a shot up at {up} degrees met the scene at {shot.BallReference.Pose.Position} before it had left the area");
                            stopped++;
                            break;
                        }

                        left |= IslandArea.HasLeft(shot.BallReference.Pose.Position, shot.BallReference.Velocity.Linear, rig.Hung.Ceiling.Pose.Position.Y);
                    }

                    rig.Shots.Remove(shot);
                    rig.Hung.World.RetireBall(shot.BallReference);
                }

            Assert.True(stopped >= 20, $"{scene}: only {stopped} of 24 shots met the scene: the check above sees little");
        }

        /// <summary>
        /// The session asks the one rule at both of its doors, of the glass where it stands: the watch that decides an escape, and
        /// the hole that swallows the shots of an impossible run (#230). The hole's third shot is decided by nothing else, so a hole
        /// that asked another question could open and leave it undecided. A shot already spent breaks the run before the bounds are
        /// asked. Read off the source: no test steps a <c>GameplayScreen</c>.
        /// </summary>
        [Fact]
        public void TheSessionAsksTheOneRuleAtBothDoors()
        {
            string wormhole = Repository.Code("Game", "Screens", "GameplayScreen.Wormhole.cs");
            string watch = Repository.Body(wormhole, "private void WatchForEscapes()"), open = Repository.Body(wormhole, "private void OpenWormhole(");

            int spent = watch.IndexOf("_repeatMiss.Break();", StringComparison.Ordinal);
            int left = watch.IndexOf("if (!IslandArea.HasLeft(at, velocity, _ceilingDescent.Y)) continue;", StringComparison.Ordinal);
            int escaped = watch.IndexOf("_repeatMiss.Escaped(", StringComparison.Ordinal);
            int miss = watch.IndexOf("if (_world.DecideMiss(body)) OnShotSpent();", StringComparison.Ordinal);
            Assert.True(spent >= 0 && left > spent && escaped > left && miss > escaped,
                "WatchForEscapes breaks the run on a spent shot, asks the area, counts the escape and decides the miss, in that order");

            Assert.Contains("if (!IslandArea.HasLeft(body.Pose.Position, body.Velocity.Linear, _ceilingDescent.Y)) continue;", open);
            Assert.DoesNotContain("RADIUS", watch + Repository.Body(wormhole, "private void ResetWormhole()"));
        }

        #region No shot that lands is taken

        /// <summary>
        /// <b>No shot that would have landed is a miss by the rule</b>: 45 shots at each of three levels from all round and from
        /// five distances, one of them past the radius, at the balls, along the plate's rim and anywhere the gun can point, fired a
        /// fast player's third of a second apart with the glass coming down, and the area only watching. None that landed had been
        /// outside it, and the highest was still under the glass's upper face. The failing branch is counted in the same run: a top
        /// bound <see cref="TOO_LOW"/> lower, under the plate, takes shots that landed.
        /// <para><c>BS3D_ISLAND_AREA=&lt;shots a level&gt;[,&lt;speed&gt;]</c> runs it over the whole campaign and prints each level.</para>
        /// </summary>
        [Fact]
        public void NoShotThatLandsHadLeftTheArea()
        {
            int taken = 0, landed = 0, over = 0;

            foreach (string file in new[] { "Pennant.json", "One.json", "Drape.json" })
            {
                Sweep sweep = Fire(file, 45, 1441, ShotRig.SHOOT_SPEED, watched: 3f);
                Assert.True(sweep.Conflicts.Count == 0, string.Join(Environment.NewLine, sweep.Conflicts));
                Assert.True(sweep.Highest < 0f, $"{sweep.Level}: a shot landed that had been over the glass's upper face: {sweep.HighestHow}");

                taken += sweep.TakenTooLow;
                landed += sweep.Landed;
                over += sweep.LeftOver;
            }

            Assert.True(landed > 40 && over > 20, $"{landed} shots landed and {over} went over the top: the check above sees little");
            Assert.True(taken > 0, "a top bound under the plate took no shot that landed: the check above sees nothing");
        }

        //How much lower the failing branch's top bound stands, world units: 1.5 under the plate's underside
        private const float TOO_LOW = 5.5f;

        /// <summary>What a run of shots at one level found, with nothing decided by the area: the game as it was before the rule.</summary>
        private sealed class Sweep
        {
            public string Level;
            public int Fired, Landed, Spent, Fell, LeftOver, LeftOut;

            /// <summary>Shots that landed although the area had them outside it at some step before.</summary>
            public readonly List<string> Conflicts = new();

            /// <summary>Shots that went over the top and came back down inside the radius, still listening: what the top bound is for.</summary>
            public readonly List<string> BackDownInside = new();

            /// <summary>Shots that landed and had been over a top bound <see cref="TOO_LOW"/> lower.</summary>
            public int TakenTooLow;

            /// <summary>The highest any shot that landed was over the glass's upper face, by its centre, and how.</summary>
            public float Highest = float.MinValue;
            public string HighestHow = "";
        }

        private sealed class Flight
        {
            public PhysicsBall Ball;
            public float Over = float.MinValue, Elevation, Stand;
            public int Born;
            public string Left;
            public bool BackDown, OverTheTop, OverTooLow;
        }

        //watched: how long what is still in the air after the last shot is followed, in seconds
        private static Sweep Fire(string file, int shots, int seed, float speed, float watched)
        {
            Random random = new(seed);
            Sweep sweep = new() { Level = Path.GetFileNameWithoutExtension(file) };
            float Next(float from, float to) => from + (to - from) * (float)random.NextDouble();

            string path = ShotRig.LevelPath(file);
            int step = 0;

            while (sweep.Fired < shots)
            {
                using HungLevel hung = HungLevel.FromLevelFile(path, workerThreads: 1);
                if (Level.Load(path).Softness is SoftnessSpec softness)
                    LatticeSoftness.Apply(hung.Balls, hung.World.Simulation, new BepuPhysics.Constraints.SpringSettings(softness.Frequency, softness.Damping));
                FunnelPhysics.Build(hung.World.Simulation, hung.World.BufferPool, ArenaIsland.TOP_Y, ArenaIsland.FUNNEL_BOTTOM_Y,
                    ArenaIsland.FUNNEL_TOP_RADIUS, ArenaIsland.FUNNEL_HOLE_RADIUS, ArenaIsland.FLOOR_RADIUS, ArenaIsland.DISH_DEPTH,
                    ArenaIsland.FUNNEL_SEGMENTS);
                hung.Run(1f);

                List<PhysicsBall> inTheAir = new(), falling = new();
                BodyReference glass = hung.Ceiling;
                BallContactEventHandler handler = new(hung.World.Simulation, hung.World.Events, new KinematicBody(glass, glass.Handle),
                    hung.Map, hung.Balls, inTheAir, falling, hung.WorldOffset);
                Action contacts = () => handler.ProcessQueuedContacts();
                List<Flight> flights = new();

                float halfX = CeilingPlate.FootprintFor(hung.Map.StageSizeX) * 0.5f, halfZ = CeilingPlate.FootprintFor(hung.Map.StageSizeZ) * 0.5f;
                float near = MathF.Max(MathF.Max(halfX, halfZ) * Constants.SQRT_TWO + 2f, ArenaIsland.FUNNEL_TOP_RADIUS + 1.5f);
                float glassTarget = glass.Pose.Position.Y;
                int firedHere = 0, startBalls = hung.Map.GetBallsCount(), nextShot = step + 1;
                bool closing = false;
                int closeAt = 0, counted = -1;
                List<PhysicsBall> hanging = null;
                float lowest = 0f;

                for (; ; step++)
                {
                    //What hangs changes at a landing alone
                    if (counted != sweep.Landed) (counted, hanging) = (sweep.Landed, hung.Balls.Cast<PhysicsBall>().Where(ball => ball != null).ToList());
                    if (step % 12 == 0 || hanging.Count == 0) lowest = hanging.Count == 0 ? float.MaxValue : hanging.Min(ball => ball.BallReference.Pose.Position.Y);

                    if (!closing && (sweep.Fired >= shots || hanging.Count < startBalls / 4 || hanging.Count == 0 || lowest < ClusterHang.DEATH_Y + 0.5f))
                    {
                        //No more shots at this one: what is in the air is watched on
                        closing = true;
                        closeAt = step + (int)(watched / HungLevel.TIMESTEP);
                    }

                    if (closing && (flights.Count == 0 || step >= closeAt)) break;

                    if (!closing && step >= nextShot)
                    {
                        nextShot = step + (int)(Next(0.12f, 0.45f) / HungLevel.TIMESTEP);
                        float stand = random.Next(5) switch { 0 => near, 1 => near + 2f, 2 => near + 4f, 3 => near + 8f, _ => 31f };
                        float bearing = Next(0f, MathF.Tau);
                        XVec3 trunnion = new(MathF.Cos(bearing) * stand, CannonRig.TrunnionHeightAt(MathF.Min(stand, ArenaIsland.FLOOR_RADIUS)), MathF.Sin(bearing) * stand);
                        float bottom = glass.Pose.Position.Y - 0.5f;

                        //Half at the hanging balls and past their flanks, a third along the plate's rim, the rest anywhere the gun can point
                        XVec3 target;
                        int what = random.Next(6);
                        if (what < 3)
                        {
                            Vec3 ball = hanging[random.Next(hanging.Count)].BallReference.Pose.Position;
                            target = new XVec3(ball.X + Next(-1.5f, 1.5f), ball.Y + Next(-1.5f, 1.5f), ball.Z + Next(-1.5f, 1.5f));
                        }
                        else if (what < 5)
                        {
                            bool alongX = random.Next(2) == 0;
                            float side = random.Next(2) == 0 ? -1f : 1f;
                            target = new XVec3(alongX ? Next(-halfX, halfX) : side * (halfX + Next(-1f, 1.5f)), bottom + Next(-2f, 5f),
                                alongX ? side * (halfZ + Next(-1f, 1.5f)) : Next(-halfZ, halfZ));
                        }
                        else
                        {
                            float up = Next(Cannon.MinElevation, Cannon.MaxElevation), aside = Next(-0.9f, 0.9f);
                            XVec3 inward = new(-MathF.Cos(bearing + aside), 0f, -MathF.Sin(bearing + aside));
                            target = trunnion + (inward * MathF.Cos(up) + XVec3.UnitY * MathF.Sin(up)) * 20f;
                        }

                        XVec3 aim = XVec3.Normalize(target - trunnion);
                        float elevation = Math.Clamp(MathF.Asin(aim.Y), Cannon.MinElevation, Cannon.MaxElevation);
                        XVec3 level = XVec3.Normalize(new XVec3(aim.X, 0f, aim.Z));
                        aim = level * MathF.Cos(elevation) + XVec3.UnitY * MathF.Sin(elevation);

                        PhysicsBall shot = new()
                        {
                            Type = hanging[random.Next(hanging.Count)].Type,
                            BallReference = hung.World.AddShotBall((trunnion + aim * 2.5f).ToNumerics(), aim.ToNumerics() * speed, handler),
                        };
                        inTheAir.Add(shot);
                        flights.Add(new Flight { Ball = shot, Born = step, Elevation = elevation * 180f / MathF.PI, Stand = stand });
                        sweep.Fired++;

                        //The glass comes down a step every eighth shot, as a level's pressure does
                        if (++firedHere % 8 == 0) glassTarget -= 0.6f;
                    }

                    if (glass.Pose.Position.Y > glassTarget)
                    {
                        hung.World.Simulation.Awakener.AwakenBody(glass.Handle);
                        foreach (PhysicsBall ball in hanging) hung.World.Simulation.Awakener.AwakenBody(ball.BallReference.Handle);
                        glass.Pose.Position.Y = MathF.Max(glassTarget, glass.Pose.Position.Y - 1.5f * HungLevel.TIMESTEP);
                    }

                    hung.World.Step(HungLevel.TIMESTEP, contacts);
                    float top = CeilingPlate.TopFaceY(glass.Pose.Position.Y);

                    for (int i = flights.Count - 1; i >= 0; i--)
                    {
                        Flight flight = flights[i];
                        BodyReference body = flight.Ball.BallReference;

                        if (!inTheAir.Contains(flight.Ball))
                        {
                            sweep.Landed++;
                            string how = string.Create(CultureInfo.InvariantCulture,
                                $"{flight.Elevation:0.0} degrees from {flight.Stand:0.0} out, landed {(step - flight.Born) * HungLevel.TIMESTEP:0.00} s after it was fired, at the most {flight.Over:0.00} over the glass");
                            if (flight.Left != null) sweep.Conflicts.Add($"{sweep.Level}: {how}; {flight.Left}");
                            if (flight.OverTooLow) sweep.TakenTooLow++;
                            if (flight.Over > sweep.Highest) (sweep.Highest, sweep.HighestHow) = (flight.Over, how);
                            flights.RemoveAt(i);
                            continue;
                        }

                        Vec3 at = body.Pose.Position, velocity = body.Velocity.Linear;
                        bool spent = !hung.World.Events.IsListener(body.CollidableReference);

                        if (spent || at.Y < -42f)
                        {
                            if (spent) sweep.Spent++; else sweep.Fell++;
                            inTheAir.Remove(flight.Ball);
                            hung.World.RetireBall(body);
                            flights.RemoveAt(i);
                            continue;
                        }

                        flight.Over = MathF.Max(flight.Over, at.Y - top);
                        flight.OverTooLow |= IslandArea.HasLeft(at, velocity, glass.Pose.Position.Y - TOO_LOW);
                        float out2 = at.X * at.X + at.Z * at.Z;

                        if (flight.Left == null && IslandArea.HasLeft(at, velocity, glass.Pose.Position.Y))
                        {
                            flight.OverTheTop = out2 < IslandArea.RADIUS * IslandArea.RADIUS;
                            if (flight.OverTheTop) sweep.LeftOver++; else sweep.LeftOut++;
                            flight.Left = string.Create(CultureInfo.InvariantCulture,
                                $"left {(flight.OverTheTop ? "over the top" : "past the radius")} at ({at.X:0.0},{at.Y:0.0},{at.Z:0.0}), v ({velocity.X:0},{velocity.Y:0},{velocity.Z:0}), {(step - flight.Born) * HungLevel.TIMESTEP:0.00} s after it was fired");
                        }

                        //Came down again inside the radius after it had been over the top, still listening: the hole the top bound closes
                        if (flight.OverTheTop && !flight.BackDown && velocity.Y < 0f && at.Y < top && out2 < IslandArea.RADIUS * IslandArea.RADIUS)
                        {
                            flight.BackDown = true;
                            sweep.BackDownInside.Add(string.Create(CultureInfo.InvariantCulture,
                                $"{sweep.Level}: {flight.Elevation:0.0} degrees from {flight.Stand:0.0} out, {flight.Left}, back at ({at.X:0.0},{at.Y:0.0},{at.Z:0.0}), the glass's face at {top:0.0}, {(step - flight.Born) * HungLevel.TIMESTEP:0.00} s after it was fired"));
                        }
                    }

                    for (int i = falling.Count - 1; i >= 0; i--)
                    {
                        if (falling[i].BallReference.Pose.Position.Y > ArenaIsland.FUNNEL_BOTTOM_Y) continue;
                        hung.World.RetireBall(falling[i].BallReference);
                        falling.RemoveAt(i);
                    }
                }
            }

            return sweep;
        }

        /// <summary>The same over the campaign's seventy levels, printed and never gated (<see cref="NoShotThatLandsHadLeftTheArea"/>).</summary>
        [Fact]
        public void TheWholeCampaignsReport()
        {
            if (Environment.GetEnvironmentVariable("BS3D_ISLAND_AREA") is not string asked) return;

            string[] parts = asked.Split(',');
            int shots = int.Parse(parts[0], CultureInfo.InvariantCulture);
            float speed = parts.Length > 1 ? float.Parse(parts[1], CultureInfo.InvariantCulture) : ShotRig.SHOOT_SPEED;

            string[] files = LevelSet.Load(ShotRig.LevelPath("Levels.json")).Levels.Take(70).Select(entry => entry.File).ToArray();
            Sweep[] found = new Sweep[files.Length];
            Parallel.For(0, files.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) },
                i => found[i] = Fire(files[i], shots, 1441 + i, speed, watched: 15f));

            foreach (Sweep s in found.OrderByDescending(s => s.Highest)) output.WriteLine(Line(s.Level, [s]) + ": " + s.HighestHow);
            foreach (string back in found.SelectMany(s => s.BackDownInside)) output.WriteLine("CAME BACK DOWN " + back);
            foreach (string conflict in found.SelectMany(s => s.Conflicts)) output.WriteLine("LANDED AFTER IT HAD LEFT " + conflict);
            output.WriteLine(Line($"All, at {speed} units a second", found));
        }

        private static string Line(string name, IReadOnlyCollection<Sweep> of) => string.Create(CultureInfo.InvariantCulture,
            $"{name}: {of.Sum(s => s.Fired)} fired, {of.Sum(s => s.Landed)} landed, {of.Sum(s => s.Spent)} spent, {of.Sum(s => s.Fell)} fell past everything, {of.Sum(s => s.LeftOver)} left over the top, {of.Sum(s => s.LeftOut)} past the radius, {of.Sum(s => s.BackDownInside.Count)} over the top came back down inside, {of.Sum(s => s.Conflicts.Count)} landed after they had left; the highest landing {of.Max(s => s.Highest):0.00} over the glass's upper face");

        #endregion
    }
}
