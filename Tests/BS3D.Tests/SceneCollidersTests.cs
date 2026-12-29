using BepuPhysics;
using BepuUtilities;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.Physics;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using Xunit;
using Vec3 = System.Numerics.Vector3;

namespace BS3D.Tests
{
    /// <summary>
    /// The scene's physical outline (#1343, <see cref="SceneColliders"/>, <see cref="SceneryLitter"/>): a ball that leaves
    /// the island comes down on the ground the scene draws and stays on it, at the gun's speed too, and a shot that does
    /// is spent; the island's own floor is what it was, and the drain still ends at the kill plane; the ground slows what
    /// rolls on it, lets it sleep and holds nothing in the air; no static's bounds reach the field; and more balls than
    /// the cap lying out there shed the ones down the longest.
    /// <para>
    /// The grounds are the game's own: <see cref="SceneSolids"/>' factories on the default configs and seeds, the ones the
    /// backdrops call with the live ones.
    /// </para>
    /// <para>
    /// What only a run checks: that the hosts build the colliders for the scene on screen and not with the Scenery row off,
    /// that a shot's <c>Vanish</c> reaches its instance, and how the balls look lying there. The tests compile no screen.
    /// </para>
    /// </summary>
    public class SceneCollidersTests
    {
        private const float STEP = PhysicsWorld.FIXED_TIMESTEP;

        //The frame the Game culls by: a 60 Hz frame is two of the world's fixed steps
        private const float FRAME = 2f * STEP;

        //GameplayScreen.KILL_PLANE_Y, which the tests cannot reference (LooseBallTimeoutTests' copy)
        private const float KILL_PLANE_Y = -42f;

        private static readonly float RADIUS = BallsConstraintsBuilder.BALL_RADIUS;

        private static readonly Action NO_CONTACT_WORK = () => { };

        private static readonly AuroraSceneConfig AuroraConfig = new();
        private static readonly AuroraMoundMap AuroraMounds = AuroraMoundMap.Bake(
            ForestScatterRenderer.Plant(ForestScatterRenderer.DEFAULT_SEED, AuroraConfig.Terrain,
                (x, z) => TerrainMirror.AuroraBase(x, z, AuroraConfig)), AuroraConfig);

        /// <summary>The scenes whose ground is a height, each on the ground its backdrop hands out.</summary>
        private static SceneSolids Solids(string scene) => scene switch
        {
            "meadow" => SceneSolids.Meadow(new MeadowSceneConfig(), MeadowScatter.DEFAULT_SEED),
            "forest" => SceneSolids.Forest(new ForestSceneConfig(), ForestScatterRenderer.DEFAULT_SEED),
            "moon" => SceneSolids.Moon(new MoonSceneConfig().Terrain, MoonBackdrop.BANK_SEED),
            "outback" => SceneSolids.Outback(new OutbackSceneConfig(), OutbackBackdrop.BERM_SEED),
            "savanna" => SceneSolids.Savanna(new SavannaSceneConfig(), SavannaScatter.DEFAULT_SEED),
            "polar" => SceneSolids.Polar(new PolarSceneConfig()),
            "tropical" => SceneSolids.Tropical(new TropicalSceneConfig(), TropicalBackdrop.BERM_SEED),
            "volcano" => SceneSolids.Volcano(new VolcanoLava(new VolcanoSceneConfig(), 0)),
            "mars" => SceneSolids.Mars(new MarsSceneConfig().Terrain, MarsBackdrop.BERM_SEED),
            "grid" => SceneSolids.Grid(new GridSceneConfig(), 0),
            "potato-meadow" => PotatoBackdrop.SolidsOf(SceneKind.Meadow, 0, null, ArenaIsland.TERRAIN_HOLE_RADIUS, KILL_PLANE_Y),
            "potato-desert" => PotatoBackdrop.SolidsOf(SceneKind.Desert, 0, null, ArenaIsland.TERRAIN_HOLE_RADIUS, KILL_PLANE_Y),
            "potato-mountain" => PotatoBackdrop.SolidsOf(SceneKind.Mountain, 0, null, ArenaIsland.TERRAIN_HOLE_RADIUS, KILL_PLANE_Y),
            "potato-aurora" => PotatoBackdrop.SolidsOf(SceneKind.Aurora, 0, null, ArenaIsland.TERRAIN_HOLE_RADIUS, KILL_PLANE_Y),
            "potato-grid" => PotatoBackdrop.SolidsOf(SceneKind.Grid, 0, null, ArenaIsland.TERRAIN_HOLE_RADIUS, KILL_PLANE_Y),
            "desert" => SceneSolids.Desert(new DesertSceneConfig()),
            "mountain" => SceneSolids.Mountain(new MountainSceneConfig(), 9100),
            "aurora" => SceneSolids.Aurora((x, z) => TerrainMirror.Aurora(x, z, AuroraConfig, AuroraMounds)),
            _ => throw new ArgumentOutOfRangeException(nameof(scene)),
        };

        /// <summary>A world with a scene's colliders in it, the ground's hold on the balls it is handed, and no cluster.</summary>
        internal sealed class Scenery : IDisposable
        {
            public PhysicsWorld World { get; } = new(workerThreads: 1);
            public List<PhysicsBall> Balls { get; } = new();
            public SceneSolids Solids { get; }
            public SceneColliders Colliders { get; }

            /// <param name="floor">Whether the island's own floor is built too (<see cref="FunnelPhysics"/>), as a level's is.</param>
            /// <param name="drag">Whether the ground slows what rolls on it, as a host's per-step forces do.</param>
            /// <param name="whole">Whether the far ground is built at once. A host builds its sectors a frame apart, and only
            /// the test of that waits for them.</param>
            public Scenery(SceneSolids solids, bool floor = false, bool drag = true, bool whole = true)
            {
                Solids = solids;
                Colliders = SceneColliders.Build(World.Simulation, World.BufferPool, solids);

                if (whole) Colliders.BuildRest();

                if (floor)
                    FunnelPhysics.Build(World.Simulation, World.BufferPool, ArenaIsland.TOP_Y, ArenaIsland.FUNNEL_BOTTOM_Y,
                        ArenaIsland.FUNNEL_TOP_RADIUS, ArenaIsland.FUNNEL_HOLE_RADIUS, ArenaIsland.FLOOR_RADIUS,
                        ArenaIsland.DISH_DEPTH, ArenaIsland.FUNNEL_SEGMENTS);

                if (drag) World.PerStepForces = dt => Colliders.Hold(Balls, dt);
            }

            /// <summary>A loose ball off the shot's own template, swept as a shot is.</summary>
            public PhysicsBall Loose(Vec3 at, Vec3 velocity = default)
            {
                PhysicsBall ball = new() { BallReference = World.AddLooseBall(at, velocity), Type = BallType.Type1, Kind = BallKind.Normal };
                Balls.Add(ball);
                return ball;
            }

            /// <summary>A ball set down on the ground at a point, at rest.</summary>
            public PhysicsBall SetDown(float x, float z) => Loose(new Vec3(x, Solids.Ground(x, z) + RADIUS + 0.01f, z));

            public void Run(float seconds, Action afterStep = null)
            {
                int steps = (int)MathF.Round(seconds / STEP);
                for (int i = 0; i < steps; i++)
                {
                    World.Step(STEP, NO_CONTACT_WORK);
                    afterStep?.Invoke();
                }
            }

            /// <summary>How far over the ground under it a ball's lowest point is: zero for a ball resting on the level.</summary>
            public float Clearance(PhysicsBall ball)
            {
                Vec3 at = ball.BallReference.Pose.Position;
                return at.Y - RADIUS - Solids.Ground(at.X, at.Z);
            }

            public void Dispose() => World.Dispose();
        }

        private static float Distance(PhysicsBall ball)
        {
            Vec3 at = ball.BallReference.Pose.Position;
            return MathF.Sqrt(at.X * at.X + at.Z * at.Z);
        }

        /// <summary>
        /// Balls dropped round the island, from its foot out to 120 units, come to lie on the ground that is drawn: none
        /// passes through to the kill plane and none hangs over the ground or stands in it. The allowance is a ball on a
        /// slope (its centre stands off the ground along the slope's normal, not straight up) and the collider's flat
        /// facets under a curved field, which grow with the distance. Seen to fail with the collider a unit under the
        /// ground it was built from, and with the triangles wound the other way (every ball falls through). No ball is set
        /// down at the foot of a cliff past the near rings (<c>OnACliff</c>: the outback's formations), where the facet
        /// across the wall stands over the foot and a ball set under it falls through its back; at most three of the 72,
        /// a rule seen to fire at nine with a test that took a hillside for a cliff.
        /// </summary>
        [Theory]
        [InlineData("meadow")]
        [InlineData("desert")]
        [InlineData("mountain")]
        [InlineData("aurora")]
        [InlineData("forest")]
        [InlineData("moon")]
        [InlineData("outback")]
        [InlineData("savanna")]
        [InlineData("polar")]
        [InlineData("tropical")]
        [InlineData("volcano")]
        [InlineData("grid")]
        [InlineData("potato-meadow")]
        [InlineData("potato-desert")]
        [InlineData("potato-mountain")]
        [InlineData("potato-aurora")]
        [InlineData("potato-grid")]
        [InlineData("mars")]
        public void ABallDroppedRoundTheIslandLiesOnTheGroundThatIsDrawn(string scene)
        {
            using Scenery scenery = new(Solids(scene));

            float[] radii = { 27f, 28.5f, 31f, 40f, 70f, 120f };
            int cliffs = 0;
            for (int r = 0; r < radii.Length; r++)
                for (int a = 0; a < 12; a++)
                {
                    float angle = (a + r * 0.37f) / 12f * MathF.Tau;
                    float x = radii[r] * MathF.Cos(angle), z = radii[r] * MathF.Sin(angle);

                    //Not at a cliff's foot (the outback's formations): there the collider is the facet across the wall, which
                    //stands over the foot, and a ball set down under it falls through its back. Few, or the rig says nothing
                    if (OnACliff(scenery.Solids.Ground, x, z, radii[r])) { cliffs++; continue; }
                    scenery.Loose(new Vec3(x, scenery.Solids.Ground(x, z) + 3f, z));
                }
            Assert.True(cliffs <= 3, $"{scene}: {cliffs} of the 72 drops are at a cliff");

            scenery.Run(8f);

            foreach (PhysicsBall ball in scenery.Balls)
            {
                Vec3 at = ball.BallReference.Pose.Position;
                float allowed = Distance(ball) < 80f ? NEAR_ALLOWANCE : FAR_ALLOWANCE;

                Assert.True(MathF.Abs(scenery.Clearance(ball)) <= allowed,
                    FormattableString.Invariant($"{scene}: a ball at ({at.X:0.0}, {at.Y:0.00}, {at.Z:0.0}) is {scenery.Clearance(ball):0.00} over the ground"));
            }
        }

        //Whether a facet across a point past the near rings stands more than a ball's size over the ground there
        //(SceneColliders: past NEAR_REACH each ring is a facet's width past the last, 2.3 units at 70 out and 3.9 at 120):
        //the foot of a cliff, which the collider spans with one facet. A hillside is flat to its facet, so only a bend in the
        //ground counts; within the near rings (half a unit apart) the bank is the collider's as it is drawn
        private static bool OnACliff(Func<float, float, float> ground, float x, float z, float radius)
        {
            if (radius < ArenaIsland.RADIUS + SceneColliders.NEAR_REACH) return false;

            const float OVER = 1f;
            float reach = MathF.Tau * radius / SceneColliders.SEGMENTS, here = ground(x, z);
            for (int i = 0; i < 4; i++)
            {
                float angle = i * MathF.PI / 4f, dx = reach * MathF.Cos(angle), dz = reach * MathF.Sin(angle);
                if ((ground(x + dx, z + dz) + ground(x - dx, z - dz)) * 0.5f - here > OVER) return true;
            }
            return false;
        }

        //How far a resting ball's lowest point may stand from the exact ground under it, within the near sectors and
        //past them (see the test above for what the allowance is made of)
        private const float NEAR_ALLOWANCE = 0.3f;
        private const float FAR_ALLOWANCE = 0.8f;

        /// <summary>
        /// A ball at the gun's 200 units a second does not pass through the ground: fired down at it steeply, at 45° and
        /// grazing, it is never under it on any step and is on it at the end. What this holds is
        /// <see cref="SceneColliders.Hold"/>'s look ahead: the shot's swept collidable does not hold a ball against a mesh
        /// (see <see cref="SceneColliders"/>' remarks). Seen to fail without it (a shot 485 to 2462 units under the
        /// ground in three of the scenes), and with the collider a unit low or wound the other way.
        /// </summary>
        [Theory]
        [InlineData("meadow")]
        [InlineData("desert")]
        [InlineData("mountain")]
        [InlineData("aurora")]
        [InlineData("forest")]
        [InlineData("moon")]
        [InlineData("outback")]
        [InlineData("savanna")]
        [InlineData("polar")]
        [InlineData("tropical")]
        [InlineData("volcano")]
        [InlineData("grid")]
        [InlineData("potato-meadow")]
        [InlineData("potato-desert")]
        [InlineData("potato-mountain")]
        [InlineData("potato-aurora")]
        [InlineData("potato-grid")]
        [InlineData("mars")]
        public void AShotAtTheGunsSpeedStopsOnTheGround(string scene)
        {
            using Scenery scenery = new(Solids(scene));

            //Each shot starts over the ground at one radius and is aimed at the ground at another, along its own bearing
            (float FromRadius, float Height, float ToRadius, float Bearing)[] shots =
            {
                (40f, 30f, 42f, 0.3f),      //steeply down
                (35f, 25f, 60f, 1.9f),      //at 45°
                (30f, 2.5f, 75f, 3.4f),     //grazing, as a flat shot off the island comes down
                (60f, 6f, 30f, 5.0f),       //and coming back in towards the drum
            };

            foreach (var shot in shots)
            {
                float cos = MathF.Cos(shot.Bearing), sin = MathF.Sin(shot.Bearing);
                Vec3 from = new(shot.FromRadius * cos, 0f, shot.FromRadius * sin);
                from.Y = scenery.Solids.Ground(from.X, from.Z) + shot.Height;
                Vec3 to = new(shot.ToRadius * cos, 0f, shot.ToRadius * sin);
                to.Y = scenery.Solids.Ground(to.X, to.Z);

                scenery.Loose(from, Vec3.Normalize(to - from) * 200f);
            }

            float lowest = float.MaxValue;
            scenery.Run(10f, () =>
            {
                foreach (PhysicsBall ball in scenery.Balls)
                {
                    //A shot that runs off the beach into the lagoon is the water's from there (#1361, WaterTests), which has no bed
                    if (scene == "tropical" && Drowned(scenery, ball)) continue;
                    if (Distance(ball) < SceneColliders.FAR_RADIUS - 20f) lowest = MathF.Min(lowest, scenery.Clearance(ball));
                }
            });

            Assert.True(lowest > -FAR_ALLOWANCE, FormattableString.Invariant($"{scene}: a shot was {-lowest:0.00} under the ground"));

            foreach (PhysicsBall ball in scenery.Balls)
                if (scene != "tropical" || !Drowned(scenery, ball))
                    Assert.True(ball.BallReference.Pose.Position.Y > KILL_PLANE_Y, $"{scene}: a shot went through to the kill plane");
        }

        //Whether a ball has come to where the tropical beach's sand lies under the lagoon's level, out past its shore
        private static bool Drowned(Scenery scenery, PhysicsBall ball)
        {
            var config = new TropicalSceneConfig();
            Vec3 at = ball.BallReference.Pose.Position;
            return Distance(ball) > TropicalBackdrop.WaterClipRadius(config) && scenery.Solids.Ground(at.X, at.Z) < config.Water.LevelY;
        }

        /// <summary>
        /// A shot that comes straight down exactly on an edge two of the ground's triangles share stops on the ground like
        /// any other. The ray test is strict: a ray along a shared edge is in neither triangle, and the look ahead that
        /// found nothing let the ball through. The ground's radial edges are where a shot fired in the plane of the
        /// island's axis comes down, so <see cref="SceneColliders.Hold"/> looks again a hair to each side. Seen to fail with
        /// the one ray (6 of 1152 through).
        /// </summary>
        [Fact]
        public void AShotStraightDownOnASeamStopsOnTheGround()
        {
            using Scenery scenery = new(Solids("meadow"));

            //On the grid's own radial lines, as the collider computes them
            for (int s = 0; s < SceneColliders.SEGMENTS; s++)
            {
                float angle = s / (float)SceneColliders.SEGMENTS * MathF.Tau;
                float cos = MathF.Cos(angle), sin = MathF.Sin(angle);

                foreach (float radius in new[] { 33f, 37f, 52f, 95f, 140f, 300f })
                {
                    float x = radius * cos, z = radius * sin;
                    scenery.Loose(new Vec3(x, scenery.Solids.Ground(x, z) + 20f, z), new Vec3(0f, -200f, 0f));
                }
            }

            scenery.Run(1.5f);

            int through = 0;
            foreach (PhysicsBall ball in scenery.Balls)
                if (scenery.Clearance(ball) < -FAR_ALLOWANCE) through++;

            Assert.True(through == 0, $"{through} of {scenery.Balls.Count} shots straight down on a seam went through the ground");
        }

        /// <summary>
        /// A shot that comes down on the bank inside the Game's escape radius (the island's radius and three units) is
        /// spent by the ground, through the Game's own contact handler: nothing else would ever decide it, since the
        /// escape watch takes only a shot flying outward past that radius. The risk is the hold's own: it lands a fast
        /// ball exactly in touch, and the handler acts on a contact only once its depth is zero or more. Seen to fail (a
        /// shot through the ground, never decided) without the hold's look ahead.
        /// </summary>
        [Fact]
        public void AShotThatComesDownBesideTheIslandIsSpentByTheGround()
        {
            using ShotRig rig = new("Pennant.json");
            SceneSolids solids = Solids("meadow");
            SceneColliders colliders = SceneColliders.Build(rig.Hung.World.Simulation, rig.Hung.World.BufferPool, solids);
            rig.Hung.World.PerStepForces = dt => colliders.Hold(rig.Shots, dt);

            foreach (float radius in new[] { 27f, 28f, 28.8f })
                for (int bearing = 0; bearing < 6; bearing++)
                {
                    float angle = (bearing + radius) / 6f * MathF.Tau;
                    float x = radius * MathF.Cos(angle), z = radius * MathF.Sin(angle);
                    float ground = solids.Ground(x, z);

                    //Straight down at the gun's speed, and aslant from further out, coming in towards the drum
                    var target = new Microsoft.Xna.Framework.Vector3(x, ground, z);
                    foreach (var muzzle in new[]
                    {
                        new Microsoft.Xna.Framework.Vector3(x, ground + 12f, z),
                        new Microsoft.Xna.Framework.Vector3(1.4f * x, ground + 9f, 1.4f * z),
                        new Microsoft.Xna.Framework.Vector3(1.8f * x, ground + 4f, 1.8f * z),
                    })
                    {
                        ShotResult result = rig.Fire(muzzle, target, 0f, withoutGhost: true);

                        Assert.True(result.Outcome == ShotOutcome.Missed, FormattableString.Invariant(
                            $"a shot at ({x:0.0}, {z:0.0}) from ({muzzle.X:0.0}, {muzzle.Y:0.0}, {muzzle.Z:0.0}) ended {result.Outcome} after {result.Steps} steps"));
                        Assert.True(result.Steps < 60, $"the ground took {result.Steps} steps to spend a shot");
                    }
                }
        }

        /// <summary>
        /// The far ground comes a sector at a time, as a host builds it: <see cref="SceneColliders.Build"/> leaves it pending
        /// with the near statics alone, each <see cref="SceneColliders.BuildMore"/> adds one static, and after
        /// <see cref="SceneColliders.FAR_SECTORS"/> of them nothing is pending and one more adds nothing. A ball over the
        /// middle of every far sector then lies on the ground. Seen to fail with a sector counted and not built.
        /// </summary>
        [Fact]
        public void TheFarGroundComesASectorAtATime()
        {
            using Scenery scenery = new(Solids("meadow"), whole: false);
            SceneColliders colliders = scenery.Colliders;

            Assert.True(colliders.Pending);
            Assert.Equal(SceneColliders.NEAR_SECTORS, colliders.Statics);

            for (int sector = 1; sector <= SceneColliders.FAR_SECTORS; sector++)
            {
                Assert.True(colliders.Pending, $"nothing pending before sector {sector}");
                colliders.BuildMore();
                Assert.Equal(SceneColliders.NEAR_SECTORS + sector, colliders.Statics);
            }

            Assert.False(colliders.Pending);
            colliders.BuildMore();
            Assert.Equal(SceneColliders.NEAR_SECTORS + SceneColliders.FAR_SECTORS, colliders.Statics);

            for (int sector = 0; sector < SceneColliders.FAR_SECTORS; sector++)
            {
                float angle = (sector + 0.5f) / SceneColliders.FAR_SECTORS * MathF.Tau;
                float x = 200f * MathF.Cos(angle), z = 200f * MathF.Sin(angle);
                scenery.Loose(new Vec3(x, scenery.Solids.Ground(x, z) + 3f, z));
            }

            scenery.Run(6f);

            foreach (PhysicsBall ball in scenery.Balls)
                Assert.True(MathF.Abs(scenery.Clearance(ball)) < FAR_ALLOWANCE, FormattableString.Invariant(
                    $"a ball over the far ground ended {scenery.Clearance(ball):0.00} off it, {Distance(ball):0.0} from the axis"));
        }

        /// <summary>
        /// The island's own floor is what it was. A ball over the drain's hole falls to the kill plane; a ball on the dish
        /// rolls into the drain and reaches it too (the ground's hold wants the scenery under a ball, and there is none
        /// under the stone); and a ball that goes over the edge ends on the ground outside the drum, not inside the stone
        /// and not at the kill plane. Seen to fail with the collider a unit low or wound the other way.
        /// </summary>
        [Fact]
        public void TheDrainStillEndsAtTheKillPlaneAndTheEdgeOnTheGround()
        {
            using Scenery scenery = new(Solids("desert"), floor: true);

            PhysicsBall overTheHole = scenery.Loose(new Vec3(0f, ArenaIsland.TOP_Y + 3f, 0f));
            PhysicsBall onTheDish = scenery.Loose(new Vec3(20f, ArenaIsland.TOP_Y + RADIUS + 0.05f, 0f));
            PhysicsBall overTheEdge = scenery.Loose(new Vec3(0f, ArenaIsland.TOP_Y + RADIUS + 0.05f, 23.5f), new Vec3(0f, 0f, 6f));

            float dishLowest = float.MaxValue;
            scenery.Run(20f, () =>
            {
                //Held at the kill plane rather than retired, so the run can go on: the cull is the host's
                foreach (PhysicsBall ball in scenery.Balls)
                    if (ball.BallReference.Pose.Position.Y < KILL_PLANE_Y - 1f)
                    {
                        ball.BallReference.Pose.Position.Y = KILL_PLANE_Y - 1f;
                        ball.BallReference.Velocity.Linear = Vec3.Zero;
                    }

                dishLowest = MathF.Min(dishLowest, onTheDish.BallReference.Pose.Position.Y);
            });

            Assert.True(overTheHole.BallReference.Pose.Position.Y < KILL_PLANE_Y, "a ball over the drain's hole did not reach the kill plane");
            Assert.True(dishLowest < KILL_PLANE_Y, "a ball on the dish did not roll into the drain and reach the kill plane");

            Vec3 landed = overTheEdge.BallReference.Pose.Position;
            Assert.True(landed.Y > KILL_PLANE_Y, "a ball that went over the edge passed through the ground");
            Assert.True(Distance(overTheEdge) > ArenaIsland.RADIUS, $"a ball that went over the edge ended inside the drum, {Distance(overTheEdge):0.00} out");
            Assert.True(MathF.Abs(scenery.Clearance(overTheEdge)) <= NEAR_ALLOWANCE,
                FormattableString.Invariant($"a ball that went over the edge is {scenery.Clearance(overTheEdge):0.00} over the ground"));
            Assert.True(overTheEdge.GroundSeconds == 0f, "nothing in this test visits the litter");
        }

        /// <summary>
        /// The ground slows what rolls on it: a ball sent along the desert's flat at 10 units a second has stopped within
        /// a few seconds and its body sleeps, where the same ball in a world without the ground's hold is still rolling
        /// (Bepu's spheres have no rolling resistance), which is the half that shows the first is the hold's doing.
        /// </summary>
        [Fact]
        public void ABallRollingOnTheGroundStopsAndSleeps()
        {
            using Scenery held = new(Solids("desert")), free = new(Solids("desert"), drag: false);

            PhysicsBall stopped = held.SetDown(40f, 0f), rolling = free.SetDown(40f, 0f);
            stopped.BallReference.Velocity.Linear = new Vec3(0f, 0f, 10f);
            rolling.BallReference.Velocity.Linear = new Vec3(0f, 0f, 10f);

            held.Run(6f);
            free.Run(6f);

            Assert.True(rolling.BallReference.Velocity.Linear.Length() > 3f,
                $"the ball with nothing holding it stopped by itself ({rolling.BallReference.Velocity.Linear.Length():0.00} units/s): the test shows nothing");
            Assert.Equal(0f, stopped.BallReference.Velocity.Linear.Length());
            Assert.False(stopped.BallReference.Awake, "a ball at rest on the ground did not go to sleep");
            Assert.True(MathF.Abs(held.Clearance(stopped)) <= NEAR_ALLOWANCE);
        }

        //A ground level round the island that rises beyond HILLSIDE_FOOT along +X at a slope: a hillside facing the island
        private static SceneSolids Hillside(float degrees)
        {
            float rise = MathF.Tan(degrees * MathF.PI / 180f);
            return new SceneSolids((x, z) => HILLSIDE_FOOT_Y + MathF.Max(0f, x - HILLSIDE_FOOT) * rise);
        }

        private const float HILLSIDE_FOOT = 40f, HILLSIDE_FOOT_Y = -13.5f;

        //Off the ground's radial seams (SceneColliders.SEGMENTS round), where the ray down would meet no facet
        private const float HILLSIDE_Z = 3.7f;

        /// <summary>
        /// The owner's note on #1344's verdict (#1347): a ball shot up a hillside rolled up it and stayed where it stopped.
        /// One sent up a 12° slope at 8 units a second climbs, stops and rolls back down past where it set off. Seen to
        /// fail with <see cref="SceneColliders.ROLLING_RESISTANCE"/> at 0.4, its value before: the ball stayed at the top
        /// of its climb.
        /// </summary>
        [Fact]
        public void ABallThatRollsUpAHillsideRollsBackDown()
        {
            const float degrees = 12f;
            using Scenery scenery = new(Hillside(degrees));

            PhysicsBall ball = scenery.SetDown(60f, HILLSIDE_Z);
            float up = degrees * MathF.PI / 180f;
            ball.BallReference.Velocity.Linear = new Vec3(MathF.Cos(up), MathF.Sin(up), 0f) * 8f;

            float highest = 60f;
            scenery.Run(8f, () => highest = MathF.Max(highest, ball.BallReference.Pose.Position.X));

            float x = ball.BallReference.Pose.Position.X;
            Assert.True(highest > 62f, FormattableString.Invariant($"the ball climbed only to {highest:0.00}: the test shows nothing"));
            Assert.True(x < 58f, FormattableString.Invariant($"a ball that climbed from 60 to {highest:0.00} came back only to {x:0.00}"));
        }

        /// <summary>
        /// A ball let go at rest rolls down a slope a player sees as one and stays on ground that is all but level, where
        /// its body sleeps (#1347): 8° and 3°, either side of the 4.8° <see cref="SceneColliders.ROLLING_RESISTANCE"/>
        /// holds a ball on. Seen to fail with it at 0.4 (the ball on 8° stayed) and at 0.02 (the one on 3° rolled on).
        /// </summary>
        [Fact]
        public void ABallLetGoOnASlopeRollsDownItAndOneOnLevelGroundStays()
        {
            using Scenery steep = new(Hillside(8f)), gentle = new(Hillside(3f));
            PhysicsBall rolls = steep.SetDown(60f, HILLSIDE_Z), stays = gentle.SetDown(60f, HILLSIDE_Z);

            steep.Run(4f);
            gentle.Run(4f);

            float rolled = 60f - rolls.BallReference.Pose.Position.X, crept = 60f - stays.BallReference.Pose.Position.X;
            Assert.True(rolled > 2f, FormattableString.Invariant($"a ball let go on an 8° slope rolled {rolled:0.00} down it in four seconds"));
            Assert.True(MathF.Abs(crept) < 0.05f, FormattableString.Invariant($"a ball let go on a 3° slope moved {crept:0.000}"));
            Assert.False(stays.BallReference.Awake, "a ball at rest on all but level ground did not go to sleep");
        }

        /// <summary>
        /// The big top's seats are steps the pass draws as a smooth 25.5° rake (<see cref="SceneSolids.Steps"/>): a ball
        /// let go on them stays, as on a step, where on a hillside as steep it rolls down (#1347). The same rake without its
        /// steps is the failing branch, built here every run: the same ball rolls down it. An outline with more standing
        /// on it (<see cref="SceneSolids.With"/>) keeps its steps.
        /// </summary>
        [Fact]
        public void ABallOnTheBigTopsSeatsStaysWhereItIs()
        {
            CircusSceneConfig config = new();
            SceneSolids tent = SceneSolids.Circus(config);
            SceneSolids smooth = new(tent.Ground, tent.GroundReach, null, null, tent.Triangles.ToArray());
            Assert.NotNull(tent.Steps);
            Assert.NotNull(tent.With(null, null, null).Steps);

            //Halfway up the rake, across the tent from the entrance, the ball's centre a radius off the cone
            CircusSeatingConfig seats = config.Seating;
            float slope = seats.RowRise / seats.RowDepth, radius = 70f;
            float bearing = (seats.EntranceBearingDegrees + 180f) * MathF.PI / 180f;
            float rakeY = config.Ring.FloorY + seats.RowRise + (radius - seats.InnerRadius) * slope;
            Vec3 at = new(MathF.Cos(bearing) * radius, rakeY + RADIUS * MathF.Sqrt(1f + slope * slope) + 0.01f, MathF.Sin(bearing) * radius);

            using Scenery onSteps = new(tent), onRamp = new(smooth);
            PhysicsBall stays = onSteps.Loose(at), rolls = onRamp.Loose(at);

            onSteps.Run(4f);
            onRamp.Run(4f);

            float down = radius - Distance(rolls), moved = Vec3.Distance(at, stays.BallReference.Pose.Position);
            Assert.True(down > 2f, FormattableString.Invariant($"on the rake without its steps the ball came only {down:0.00} down: the test shows nothing"));
            Assert.True(moved < 0.1f, FormattableString.Invariant($"a ball let go on the seats moved {moved:0.000}"));
            Assert.False(stays.BallReference.Awake, "a ball at rest on the seats did not go to sleep");
        }

        /// <summary>
        /// On the Potato path the big top's seats are rows of treads and risers (<see cref="PotatoBackdrop.BigTopSeats"/>), and
        /// a ball let go over one lies on the tread that is drawn, not on the smooth rake the desktop's pass traces, which
        /// stands up to a row's rise over the back of each tread. Seen to fail with the desktop's tent on the Potato path.
        /// </summary>
        [Fact]
        public void ABallOnThePotatoBigTopsSeatsLiesOnTheTreadThatIsDrawn()
        {
            CircusSceneConfig config = new();
            CircusSeatingConfig seats = config.Seating;
            var (red, redIndices, wood, woodIndices) = PotatoBackdrop.BigTopSeats(seats, config.Ring.FloorY);

            //Two thirds of the way back over the ninth row's tread, across the tent from the entrance
            float radius = seats.InnerRadius + seats.RowDepth * 8.66f;
            float bearing = (seats.EntranceBearingDegrees + 180f) * MathF.PI / 180f;
            float x = MathF.Cos(bearing) * radius, z = MathF.Sin(bearing) * radius;
            float drawn = MathF.Max(HighestUnder(red, redIndices, x, z), HighestUnder(wood, woodIndices, x, z));
            float rake = config.Ring.FloorY + seats.RowRise + (radius - seats.InnerRadius) * seats.RowRise / seats.RowDepth;
            Assert.True(rake - drawn > 0.4f, FormattableString.Invariant($"the rake stands only {rake - drawn:0.00} over the tread there: the test shows nothing"));

            using Scenery tent = new(PotatoBackdrop.SolidsOf(SceneKind.Circus, 0, null, ArenaIsland.TERRAIN_HOLE_RADIUS, KILL_PLANE_Y));
            PhysicsBall ball = tent.Loose(new Vec3(x, rake + 2f, z));
            tent.Run(3f);

            float lies = ball.BallReference.Pose.Position.Y - RADIUS;
            Assert.True(MathF.Abs(lies - drawn) < 0.05f, FormattableString.Invariant($"the ball lies {lies - drawn:+0.00;-0.00} off the drawn tread"));
        }

        //The highest of a mesh's triangles over (x, z), or negative infinity
        private static float HighestUnder(Microsoft.Xna.Framework.Graphics.VertexPositionNormalTexture[] vertices, int[] indices, float x, float z)
        {
            float best = float.NegativeInfinity;
            for (int i = 0; i + 2 < indices.Length; i += 3)
            {
                var a = vertices[indices[i]].Position; var b = vertices[indices[i + 1]].Position; var c = vertices[indices[i + 2]].Position;
                float d = (b.Z - c.Z) * (a.X - c.X) + (c.X - b.X) * (a.Z - c.Z);
                if (MathF.Abs(d) < 1e-6f) continue;
                float u = ((b.Z - c.Z) * (x - c.X) + (c.X - b.X) * (z - c.Z)) / d;
                float v = ((c.Z - a.Z) * (x - c.X) + (a.X - c.X) * (z - c.Z)) / d;
                if (u < 0f || v < 0f || u + v > 1f) continue;
                best = MathF.Max(best, u * a.Y + v * b.Y + (1f - u - v) * c.Y);
            }
            return best;
        }

        /// <summary>
        /// The ground holds what is on it and nothing in the air: two balls that go over the edge touching each other fall
        /// as fast as one alone. A drop spills over the rim in bunches, and two balls knocked together carry a constraint
        /// for those steps as a ball on the ground does. Seen to fail (six steps in touch, and the pair 0.195 of a unit
        /// behind after a second) with the hold given to every ball past the island's radius that touches anything.
        /// </summary>
        [Fact]
        public void BallsFallingTogetherPastTheEdgeFallFreely()
        {
            using Scenery scenery = new(Solids("desert"));

            float height = scenery.Solids.Ground(40f, 0f) + 40f;
            PhysicsBall alone = scenery.Loose(new Vec3(40f, height, 0f));

            //Drifting into each other, as balls jostled over the rim do: they meet in the first steps and fall on in touch
            PhysicsBall one = scenery.Loose(new Vec3(-40f, height, 0f), new Vec3(1f, 0f, 0f));
            PhysicsBall other = scenery.Loose(new Vec3(-40f + 2f * RADIUS + 0.05f, height, 0f), new Vec3(-1f, 0f, 0f));

            int stepsInTouch = 0, steps = 0;
            scenery.Run(1f, () =>
            {
                steps++;
                if (one.BallReference.Constraints.Count > 0 && other.BallReference.Constraints.Count > 0) stepsInTouch++;
            });

            Assert.True(stepsInTouch > 0, $"the pair never touched in {steps} steps: the test shows nothing");

            float behind = one.BallReference.Pose.Position.Y - alone.BallReference.Pose.Position.Y;
            Assert.True(MathF.Abs(behind) < 0.01f,
                FormattableString.Invariant($"the pair, in touch for {stepsInTouch} steps, is {behind:0.000} units behind the ball falling alone"));
        }

        /// <summary>The nearest a static's bounds come to the island's axis, over every static of a simulation.</summary>
        private static float NearestToTheAxis(Simulation simulation)
        {
            float nearest = float.MaxValue;

            for (int i = 0; i < simulation.Statics.Count; i++)
            {
                BoundingBox bounds = simulation.Statics[simulation.Statics.IndexToHandle[i]].BoundingBox;

                //The box's closest point to the axis, at any height
                float x = MathF.Max(bounds.Min.X, MathF.Min(0f, bounds.Max.X));
                float z = MathF.Max(bounds.Min.Z, MathF.Min(0f, bounds.Max.Z));
                nearest = MathF.Min(nearest, MathF.Sqrt(x * x + z * z));
            }

            return nearest;
        }

        /// <summary>
        /// No scene static's bounds come within <see cref="SceneColliders.CLEAR_RADIUS"/> of the island's axis, so nothing of the hanging
        /// cluster and nothing going down the drain is ever tested against the scenery: the level's step costs what it
        /// did. The ground in one piece is the failing branch, built here every run: its bounds hold the axis itself.
        /// </summary>
        [Theory]
        [InlineData("meadow")]
        [InlineData("desert")]
        [InlineData("mountain")]
        [InlineData("aurora")]
        [InlineData("forest")]
        [InlineData("moon")]
        [InlineData("outback")]
        [InlineData("savanna")]
        [InlineData("polar")]
        [InlineData("tropical")]
        [InlineData("volcano")]
        [InlineData("grid")]
        [InlineData("potato-meadow")]
        [InlineData("potato-desert")]
        [InlineData("potato-mountain")]
        [InlineData("potato-aurora")]
        [InlineData("potato-grid")]
        [InlineData("mars")]
        public void NoStaticsBoundsReachTheField(string scene)
        {
            using Scenery scenery = new(Solids(scene));

            //The ground's sectors, and one static a box or a cylinder (the Grid's solids)
            Assert.Equal(SceneColliders.NEAR_SECTORS + SceneColliders.FAR_SECTORS + scenery.Solids.Boxes.Length + scenery.Solids.Cylinders.Length,
                scenery.Colliders.Statics);
            Assert.Equal(scenery.Colliders.Statics, scenery.World.Simulation.Statics.Count);

            float nearest = NearestToTheAxis(scenery.World.Simulation);
            Assert.True(nearest >= SceneColliders.CLEAR_RADIUS, FormattableString.Invariant($"{scene}: a static's bounds come within {nearest:0.0} of the axis"));

            using PhysicsWorld whole = new(workerThreads: 1);
            SceneColliders built = SceneColliders.BuildSectors(whole.Simulation, whole.BufferPool, Solids(scene), 1, 1);
            built.BuildRest();

            Assert.Equal(scenery.Colliders.Triangles, built.Triangles);
            Assert.True(NearestToTheAxis(whole.Simulation) < 1f, "the ground in one piece did not hold the axis: the check above sees nothing");
        }

        /// <summary>
        /// A scene changed under a running level takes its outline with it (#1344; the owner changed the scene from the pause
        /// and shot into the old scene's shape): <see cref="SceneColliders.Remove"/> leaves the world without one of its
        /// statics, a ball asleep on the old ground falls (Bepu wakes it), and the next scene's outline built into the same
        /// world holds a ball as a level's own does. Seen to fail with <c>Remove</c> emptied: the ball stays where it slept.
        /// </summary>
        [Fact]
        public void TheOutlineGoesWithTheSceneAndWhatLayOnItFalls()
        {
            using Scenery desert = new(Solids("desert"));

            PhysicsBall lying = desert.SetDown(40f, 0f);
            desert.Run(4f);
            Assert.False(lying.BallReference.Awake, "the ball set down on the desert never went to sleep: the wake below shows nothing");
            float slept = lying.BallReference.Pose.Position.Y;

            desert.Colliders.Remove();

            Assert.Equal(0, desert.Colliders.Statics);
            Assert.Equal(0, desert.World.Simulation.Statics.Count);
            Assert.False(desert.Colliders.Pending);

            desert.World.PerStepForces = null;
            desert.Run(1f);
            Assert.True(lying.BallReference.Pose.Position.Y < slept - 3f, FormattableString.Invariant(
                $"the ball that slept on the desert at {slept:0.00} is at {lying.BallReference.Pose.Position.Y:0.00} a second after the desert went"));

            //The meadow's outline into the same world, as the level's next frame builds it
            SceneSolids meadow = Solids("meadow");
            SceneColliders next = SceneColliders.Build(desert.World.Simulation, desert.World.BufferPool, meadow);
            next.BuildRest();
            Assert.Equal(next.Statics, desert.World.Simulation.Statics.Count);

            PhysicsBall landed = desert.Loose(new Vec3(-30f, meadow.Ground(-30f, 25f) + 6f, 25f));
            desert.World.PerStepForces = dt => next.Hold(desert.Balls, dt);
            desert.Run(3f);

            Vec3 at = landed.BallReference.Pose.Position;
            float clearance = at.Y - RADIUS - meadow.Ground(at.X, at.Z);
            Assert.True(MathF.Abs(clearance) <= NEAR_ALLOWANCE, FormattableString.Invariant(
                $"a ball dropped on the meadow's outline after the desert's went lies {clearance:0.000} off its ground"));
        }

        /// <summary>
        /// The level's world asks after the scene on every frame it steps (#1344): no test steps a <c>GameplayScreen</c> (it
        /// needs the live game), so the hand-over is read off the source. The outline is rebuilt when the scene drawn, the
        /// Scenery row or the tier's planting (#1345: the forest's and the aurora's wood is the tier's; #1439: the forest's snags
        /// come with Medium) is no longer what it was built for, before the steps and before the far work, and the build
        /// records all four. Without the call, or with any part of the comparison gone, the pause's Scene row is the owner's bug again.
        /// The line it writes names a planting only when the tier's changed: read off the two answers compared above it, which go by
        /// the scene as well, a step out of the forest at Medium said "Low's planting".
        /// </summary>
        [Fact]
        public void TheLevelsWorldFollowsTheSceneDrawn()
        {
            string physics = System.IO.File.ReadAllText(System.IO.Path.Combine(Repository.Root, "Game", "Screens", "GameplayScreen.Physics.cs"));

            Assert.Matches(@"private void StepPhysics\(float elapsed\)[\s\S]*?FollowSceneChange\(\);\s*\n\s*if \(_scenery is \{ Pending: true \}\) BuildMoreScenery\(\);[\s\S]*?while \(_physicsAccumulator", physics);
            Assert.Matches(@"if \(Game\.Scene == _sceneryScene && Game\.SceneryShown == _sceneryShown && Game\.SceneFineMeshes == _sceneryFine\s*\n\s*&& Game\.SceneDeadWood == _sceneryDeadWood\) return;\s*\n[\s\S]*?_scenery\?\.Remove\(\);\s*\n\s*BuildSceneColliders\(\);", physics);
            Assert.Matches(@"private void BuildSceneColliders\(\)\s*\{[^}]*?_sceneryScene = Game\.Scene;\s*\n\s*_sceneryShown = Game\.SceneryShown;\s*\n\s*_sceneryFine = Game\.SceneFineMeshes;\s*\n\s*_sceneryDeadWood = Game\.SceneDeadWood;\s*\n\s*_sceneryPlanting = Game\.ScenePlanting;[^}]*?if \(_test\.NoSceneColliders\) return;", physics);
            Assert.Contains("(Game.ScenePlanting == _sceneryPlanting ? \"\" : $\", {Game.ScenePlanting}'s planting\")", physics);
            Assert.Contains("internal string ScenePlanting => SceneFineMeshes ? \"High\" : _sceneRenderer?.ForestDeadWood == true ? \"Medium\" : \"Low\";",
                Repository.Code("Game", "BS3DGame.Scene.cs"));
        }

        /// <summary>One frame of the Game's cull over a list, with the litter: what <c>GameplayScreen.RemoveFallenBalls</c> does.</summary>
        private static int Cull(Scenery scenery, SceneryLitter litter, float seconds)
        {
            int swept = 0;
            litter.Begin();

            for (int i = scenery.Balls.Count - 1; i >= 0; i--)
            {
                //Every other ball a released one: the litter takes shots and released balls alike. The field's floor is
                //far overhead, so a released ball the litter did not take would be on the field's timeout
                BallExit exit = LooseBallTimeout.Cull(scenery.Balls[i], released: i % 2 == 0, KILL_PLANE_Y, seconds, -1000f, litter);
                if (exit == BallExit.Stays) continue;

                Assert.Equal(BallExit.Swept, exit);
                scenery.World.RetireBall(scenery.Balls[i].BallReference);
                scenery.Balls.RemoveAt(i);
                swept++;
            }

            litter.End();
            return swept;
        }

        /// <summary>
        /// Up to <see cref="SceneryLitter.CAP"/> balls lie on the scenery for as long as the level lasts, far past the
        /// field's timeout; with more, the ones down the longest go, dissolving over the loose ball's own second and not
        /// at once, and the rest stay. A ball still in the air past the island's edge is nobody's yet. Seen to fail with
        /// the sort the other way round (the newest went).
        /// </summary>
        [Fact]
        public void MoreBallsThanTheCapShedTheOnesDownTheLongest()
        {
            const int EXTRA = 5;

            using Scenery scenery = new(Solids("desert"));
            SceneryLitter litter = new();
            var order = new List<PhysicsBall>();

            //The first falls from the air out past the edge: nobody's until it lands, neither counted nor aged
            PhysicsBall first = scenery.Loose(new Vec3(60f, scenery.Solids.Ground(60f, 0f) + 30f, 0f));
            scenery.Run(FRAME);
            Assert.Equal(0, Cull(scenery, litter, FRAME));
            Assert.Equal(0f, first.GroundSeconds);
            Assert.Equal(0, litter.Lying);

            for (float clock = 0f; clock < 4f; clock += FRAME)
            {
                scenery.Run(FRAME);
                Assert.Equal(0, Cull(scenery, litter, FRAME));
            }

            Assert.True(first.GroundSeconds > 0f, "a ball that fell onto the ground was never counted as down");
            order.Add(first);

            //The rest of the cap's worth set down one frame apart, so which has been down the longest is known
            for (int i = 1; i < SceneryLitter.CAP; i++)
            {
                float angle = i / (float)SceneryLitter.CAP * MathF.Tau;
                order.Add(scenery.SetDown(45f * MathF.Cos(angle), 45f * MathF.Sin(angle)));

                scenery.Run(FRAME);
                Assert.Equal(0, Cull(scenery, litter, FRAME));
            }

            //The last of them set down a hair over the ground are still falling that hair: a ball is down once it touches
            for (int i = 0; i < 10; i++)
            {
                scenery.Run(FRAME);
                Assert.Equal(0, Cull(scenery, litter, FRAME));
            }

            Assert.Equal(SceneryLitter.CAP, litter.Lying);

            //They lie there far past the field's timeout, whole
            for (float clock = 0f; clock < 3f * LooseBallTimeout.FIELD_SECONDS; clock += FRAME)
            {
                scenery.Run(FRAME);
                Assert.Equal(0, Cull(scenery, litter, FRAME));
            }

            foreach (PhysicsBall ball in order) Assert.Equal(0f, ball.Vanish);
            Assert.True(order[0].GroundSeconds > order[^1].GroundSeconds);

            //A few more come down, and are down by the time they touch
            for (int i = 0; i < EXTRA; i++) scenery.SetDown(65f + i, 5f * i);
            for (int i = 0; i < 10; i++)
            {
                scenery.Run(FRAME);
                Assert.Equal(0, Cull(scenery, litter, FRAME));
            }

            for (int i = 0; i < order.Count; i++)
                Assert.True(order[i].Vanish > 0f == i < EXTRA, $"ball {i} of {order.Count}, down {order[i].GroundSeconds:0.00} s, has vanish {order[i].Vanish}");

            //Going, not gone: the dissolve takes its second, a few frames of which have run
            int swept = 0;
            for (float clock = 10f * FRAME; clock < LooseBallTimeout.VANISH_SECONDS - FRAME; clock += FRAME)
            {
                scenery.Run(FRAME);
                swept += Cull(scenery, litter, FRAME);
            }
            Assert.Equal(0, swept);

            for (int i = 0; i < 12; i++)
            {
                scenery.Run(FRAME);
                swept += Cull(scenery, litter, FRAME);
            }

            Assert.Equal(EXTRA, swept);
            Assert.Equal(SceneryLitter.CAP, scenery.Balls.Count);
            Assert.Equal(SceneryLitter.CAP, litter.Lying);
            for (int i = 0; i < EXTRA; i++) Assert.DoesNotContain(order[i], scenery.Balls);
            foreach (PhysicsBall ball in scenery.Balls) Assert.Equal(0f, ball.Vanish);
        }

        /// <summary>
        /// A ball on the island's own floor is not the litter's: inside the island's radius a ball that touches something
        /// is on the stone or against the cluster, where the field's timeout decides (<see cref="LooseBallTimeout"/>) and
        /// the litter would keep a ball the timeout is there to take. Seen to fail (the ball aged and counted as lying)
        /// with <see cref="SceneColliders.IsDown"/> asking nothing about the radius.
        /// </summary>
        [Fact]
        public void ABallOnTheIslandsFloorIsNotTheLitters()
        {
            using Scenery scenery = new(Solids("desert"), floor: true);
            SceneryLitter litter = new();
            PhysicsBall onTheDish = scenery.Loose(new Vec3(20f, ArenaIsland.TOP_Y + RADIUS + 0.05f, 0f));

            //A second on the dish, well inside the field's timeout
            const int FRAMES = 60;
            int framesInTouch = 0;

            for (int frame = 0; frame < FRAMES; frame++)
            {
                scenery.Run(FRAME);
                if (onTheDish.BallReference.Constraints.Count > 0) framesInTouch++;
                Assert.Equal(0, Cull(scenery, litter, FRAME));
                Assert.Equal(0, litter.Lying);
            }

            Assert.True(framesInTouch > FRAMES / 2, $"the ball touched the dish on {framesInTouch} of {FRAMES} frames: the test shows nothing");
            Assert.True(Distance(onTheDish) < ArenaIsland.RADIUS);
            Assert.Equal(0f, onTheDish.GroundSeconds);
        }

        /// <summary>
        /// A world with no scene collider culls as it did: handed no litter, a shot that has stopped is left where it is for
        /// good, as one on the island's stone always was.
        /// </summary>
        [Fact]
        public void WithoutALitterAShotAtRestStays()
        {
            using Scenery scenery = new(Solids("desert"));
            PhysicsBall shot = scenery.SetDown(40f, 0f);

            for (float clock = 0f; clock < 4f * LooseBallTimeout.FIELD_SECONDS; clock += FRAME)
            {
                scenery.Run(FRAME);
                Assert.Equal(BallExit.Stays, LooseBallTimeout.Cull(shot, released: false, KILL_PLANE_Y, FRAME, -1000f));
            }

            Assert.Equal(0f, shot.Vanish);
            Assert.Equal(0f, shot.GroundSeconds);
        }

        /// <summary>
        /// The desert's drift as a height is the sheet its mesh is cut from: the bank's full height against the drum on the
        /// face the wind hits, the ground's own level sunk a little at its toe, and nothing off the arc or past the toe.
        /// </summary>
        [Fact]
        public void TheDesertsDriftStandsWhereItsMeshDoes()
        {
            var wind = new Microsoft.Xna.Framework.Vector2(1f, 0f);
            const float INNER = 24.7f, FOOT = -5f, HEIGHT = 2.6f, REACH = 6.5f, HALF_ARC = 1.9f;

            //The drift faces into the wind: its middle is at the island's upwind side
            Assert.Equal(FOOT + HEIGHT, SandDriftMesh.SurfaceY(wind, INNER, FOOT, HEIGHT, REACH, HALF_ARC, -INNER, 0f), 3);
            Assert.Equal(FOOT - 0.35f, SandDriftMesh.SurfaceY(wind, INNER, FOOT, HEIGHT, REACH, HALF_ARC, -(INNER + REACH), 0f), 3);

            Assert.True(float.IsNegativeInfinity(SandDriftMesh.SurfaceY(wind, INNER, FOOT, HEIGHT, REACH, HALF_ARC, INNER + 1f, 0f)));
            Assert.True(float.IsNegativeInfinity(SandDriftMesh.SurfaceY(wind, INNER, FOOT, HEIGHT, REACH, HALF_ARC, -(INNER + REACH + 0.1f), 0f)));
            Assert.True(float.IsNegativeInfinity(SandDriftMesh.SurfaceY(wind, INNER, FOOT, HEIGHT, REACH, HALF_ARC, -(INNER - 0.1f), 0f)));
        }
    }
}
