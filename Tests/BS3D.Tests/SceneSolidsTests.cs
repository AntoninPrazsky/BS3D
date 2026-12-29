using BepuPhysics;
using BepuPhysics.Collidables;
using BepuPhysics.Trees;
using BepuUtilities;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.Physics;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using Xunit;
using Scenery = BS3D.Tests.SceneCollidersTests.Scenery;
using Vec3 = System.Numerics.Vector3;
using XMatrix = Microsoft.Xna.Framework.Matrix;
using XVec3 = Microsoft.Xna.Framework.Vector3;

namespace BS3D.Tests
{
    /// <summary>
    /// What stands on a scene's ground or closes it in (#1344, <see cref="SceneSolids"/>' boxes, cylinders and
    /// triangles): the big top holds what is fired in it and a ball lies in it where the tent is drawn; a shot at a
    /// tower stops on its face and a ball lies on its roof; the cavern's rock holds its shots, stands where the rock is
    /// drawn and carries a ball on its dry bed; a spruce's crown stops a shot and its skirt a ball rolled at it, and the
    /// wood's cylinders stand within what is drawn; a box and a cylinder stand as their instance does; none of it
    /// reaches the field; what is far waits its turn, nearest first; bad data is refused
    /// and counted; and a shot stopped under a roof is spent there.
    /// <para>
    /// The outlines are the game's own on the default configs and seeds, as <see cref="SceneCollidersTests"/>' grounds
    /// are. <b>The meadow's planting is not here</b>: it is built with its meshes, on a device, so what its boles, bales,
    /// boulders, bench and fences collide as is checked in a run (the Testbed's <c>collidercheck</c>); the box helper
    /// it is built with (<see cref="MeadowScatter.AddBox"/>) and the cylinders' two are held here on frames of the same
    /// making.
    /// </para>
    /// <para>
    /// <b>What a collider is compared with is the scene as drawn, never the outline it was built from</b>: a tower's
    /// matrix, a spruce's whorl plan, the hall's shell and bed. Two of these tests once took their expectation from the
    /// outline and passed with the cornice left out and with the skirt left off.
    /// </para>
    /// </summary>
    public class SceneSolidsTests
    {
        private const float STEP = PhysicsWorld.FIXED_TIMESTEP;

        //GameplayScreen.KILL_PLANE_Y, which the tests cannot reference (SceneCollidersTests' copy)
        private const float KILL_PLANE_Y = -42f;

        private static readonly float RADIUS = BallsConstraintsBuilder.BALL_RADIUS;

        private static readonly CircusSceneConfig Tent = new();

        private static readonly Lazy<CavernChamber> Hall = new(() => new CavernChamber(new CavernSceneConfig(), 0));
        private static readonly Lazy<SceneSolids> HallSolids = new(() => CavernSolids.Build(Hall.Value));

        private static readonly Lazy<City> Day = new(() => new City(new CitySceneConfig(), false, ArenaIsland.RADIUS));
        private static readonly Lazy<City> Neon = new(() => new City(new CitySceneConfig(), true, ArenaIsland.RADIUS));

        private static readonly AuroraSceneConfig AuroraConfig = new();
        private static readonly Lazy<ForestScatter> Wood = new(() => ForestScatterRenderer.Plant(ForestScatterRenderer.DEFAULT_SEED,
            AuroraConfig.Terrain, (x, z) => TerrainMirror.AuroraBase(x, z, AuroraConfig)));
        private static readonly Lazy<SceneSolids> WoodSolids = new(() =>
        {
            AuroraMoundMap mounds = AuroraMoundMap.Bake(Wood.Value, AuroraConfig);
            (List<SolidCylinder> cylinders, SolidSurface crowns) = ForestSolids.Of(Wood.Value, AuroraConfig.Terrain, fine: false, deadWood: false);
            return SceneSolids.Aurora((x, z) => TerrainMirror.Aurora(x, z, AuroraConfig, mounds)).With(null, cylinders, crowns.Points);
        });

        /// <summary>The scenes of #1344, each as its backdrop (or, for a city, its host) hands it out.</summary>
        private static SceneSolids Solids(string scene) => scene switch
        {
            "circus" => SceneSolids.Circus(Tent),
            "city" => SceneSolids.City(Day.Value, KILL_PLANE_Y),
            "neon" => SceneSolids.City(Neon.Value, KILL_PLANE_Y),
            "cavern" => HallSolids.Value,
            "aurora" => WoodSolids.Value,
            _ => throw new ArgumentOutOfRangeException(nameof(scene)),
        };

        //The nearest of a world's statics along a ray
        private struct First : IRayHitHandler
        {
            public bool Hit;
            public float T;

            public readonly bool AllowTest(CollidableReference collidable) => collidable.Mobility == CollidableMobility.Static;
            public readonly bool AllowTest(CollidableReference collidable, int childIndex) => true;

            public void OnRayHit(in RayData ray, ref float maximumT, float t, Vec3 normal, CollidableReference collidable, int childIndex)
            {
                maximumT = t;
                Hit = true;
                T = t;
            }
        }

        private static float? Ray(Scenery scenery, XVec3 from, XVec3 direction, float reach)
        {
            First first = default;
            scenery.World.Simulation.RayCast(from.ToNumerics(), direction.ToNumerics(), reach, scenery.World.BufferPool, ref first);
            return first.Hit ? first.T : null;
        }

        /// <summary>
        /// One loose ball, swept as a shot is, flown for up to <paramref name="seconds"/>: <paramref name="watch"/> is
        /// handed its place after every step and ends the flight by answering true. The ball is taken out again.
        /// </summary>
        private static void Fly(Scenery scenery, Vec3 muzzle, Vec3 velocity, float seconds, Func<Vec3, bool> watch)
        {
            scenery.Balls.Clear();
            PhysicsBall ball = scenery.Loose(muzzle, velocity);

            int steps = (int)MathF.Round(seconds / STEP);
            for (int i = 0; i < steps; i++)
            {
                scenery.World.Step(STEP, () => { });
                if (watch(ball.BallReference.Pose.Position)) break;
            }

            scenery.World.Simulation.Bodies.Remove(ball.BallReference.Handle);
            scenery.Balls.Clear();
        }

        //How close to the axis a static's bounds come, of the statics that reach down under the clear height
        private static float NearestBesideTheField(Simulation simulation)
        {
            float nearest = float.MaxValue;

            for (int i = 0; i < simulation.Statics.Count; i++)
            {
                BoundingBox bounds = simulation.Statics[simulation.Statics.IndexToHandle[i]].BoundingBox;
                if (bounds.Min.Y >= SceneColliders.CLEAR_HEIGHT) continue;

                float x = MathF.Max(bounds.Min.X, MathF.Min(0f, bounds.Max.X));
                float z = MathF.Max(bounds.Min.Z, MathF.Min(0f, bounds.Max.Z));
                nearest = MathF.Min(nearest, MathF.Sqrt(x * x + z * z));
            }

            return nearest;
        }

        /// <summary>
        /// No static of these scenes has bounds that come within <see cref="SceneColliders.CLEAR_RADIUS"/> of the axis
        /// under <see cref="SceneColliders.CLEAR_HEIGHT"/>, so the hanging cluster and the drain are never tested
        /// against a tower, a canvas or a rock: a roof's statics may stand over the axis, and only above that height.
        /// Nothing is refused, and the builder's count is the simulation's. The failing branch is built every run: one
        /// sheet laid across the island under the clear height, whose bounds hold the axis.
        /// </summary>
        [Theory]
        [InlineData("circus")]
        [InlineData("city")]
        [InlineData("neon")]
        [InlineData("cavern")]
        [InlineData("aurora")]
        public void NothingOfASceneReachesInBesideTheField(string scene)
        {
            using Scenery scenery = new(Solids(scene));

            Assert.Equal(0, scenery.Colliders.Refused);
            Assert.False(scenery.Colliders.Pending);
            Assert.Equal(scenery.Colliders.Statics, scenery.World.Simulation.Statics.Count);

            float nearest = NearestBesideTheField(scenery.World.Simulation);
            Assert.True(nearest >= SceneColliders.CLEAR_RADIUS,
                FormattableString.Invariant($"{scene}: a static under the clear height has bounds within {nearest:0.0} of the axis"));

            SolidSurface sheet = new();
            sheet.Facing(new XVec3(-60f, 0f, -50f), new XVec3(60f, 0f, -50f), new XVec3(0f, 0f, 70f), XVec3.Up * 10f);
            using Scenery across = new(new SceneSolids(null, float.PositiveInfinity, null, null, sheet.Points));
            Assert.True(NearestBesideTheField(across.World.Simulation) < 1f, "a sheet across the island did not hold the axis: the check above sees nothing");
        }

        /// <summary>
        /// Shots fired across the big top from the gun's ring, at the gun's speed and at a slower one, from flat to
        /// nearly straight up: none leaves the tent through its wall, its canvas, its crown or its floor. A ball that
        /// comes back down on the island and goes down the drain is the drain's. The failing branch is built every
        /// run: the same shots with the floor alone leave. Seen to fail, too, with the bands wound the other way.
        /// </summary>
        [Fact]
        public void TheTentHoldsWhatIsFiredInIt()
        {
            CircusTentConfig tent = Tent.Tent;
            float floorY = Tent.Ring.FloorY;

            bool Left(Vec3 at)
            {
                float r = MathF.Sqrt(at.X * at.X + at.Z * at.Z);
                return r > tent.WallRadius + 1f || at.Y > tent.CrownY + 5f || (at.Y < floorY - 1f && r > ArenaIsland.RADIUS);
            }

            int Fire(Scenery scenery, int bearings)
            {
                int left = 0;
                float[] elevations = { -5f, 0f, 5f, 10f, 20f, 30f, 45f, 60f, 70f, 80f };

                for (int b = 0; b < bearings; b++)
                    foreach (float elevation in elevations)
                        foreach (float speed in new[] { ShotRig.SHOOT_SPEED, 120f })
                        {
                            float bearing = (b + 0.37f) / bearings * MathF.Tau, e = elevation * MathF.PI / 180f;

                            //The gun stands on the ring and fires across the axis, a little off it
                            Vec3 muzzle = new(MathF.Cos(bearing) * 18f, -6.5f, MathF.Sin(bearing) * 18f);
                            float heading = bearing + MathF.PI + 0.21f * (b % 3 - 1);
                            Vec3 direction = new(MathF.Cos(heading) * MathF.Cos(e), MathF.Sin(e), MathF.Sin(heading) * MathF.Cos(e));

                            bool gone = false;
                            Fly(scenery, muzzle, direction * speed, 6f, at => (gone = Left(at)) || at.Y < KILL_PLANE_Y);
                            if (gone) left++;
                        }

                return left;
            }

            using (Scenery scenery = new(Solids("circus"), floor: true))
                Assert.Equal(0, Fire(scenery, 12));

            using Scenery open = new(new SceneSolids((_, _) => floorY, tent.WallRadius, null, null, null), floor: true);
            Assert.True(Fire(open, 2) > 20, "shots in a tent with no wall and no canvas did not leave: the check above sees nothing");
        }

        /// <summary>
        /// A ball let go in the big top comes to lie where the tent is drawn: on the sawdust, on the curb's top, on the
        /// floor between the curb and the seats and in the performers' entrance, which the seats are cut away for, and on
        /// the seats' rake at its slope. Seen to fail with the rake's rise a row higher than the pass traces it.
        /// </summary>
        [Fact]
        public void ABallLetGoInTheTentLiesWhereTheTentIsDrawn()
        {
            CircusRingConfig ring = Tent.Ring;
            CircusSeatingConfig seats = Tent.Seating;
            float floorY = ring.FloorY, slope = seats.RowRise / seats.RowDepth;
            float entrance = seats.EntranceBearingDegrees * MathF.PI / 180f;

            using Scenery scenery = new(Solids("circus"));

            void Lies(float radius, float bearing, float surfaceY, float slopeOfIt, string what)
            {
                float x = radius * MathF.Cos(bearing), z = radius * MathF.Sin(bearing);
                if (slopeOfIt > 0f) surfaceY = floorY + seats.RowRise + (radius - seats.InnerRadius) * slopeOfIt;

                PhysicsBall ball = scenery.Loose(new Vec3(x, surfaceY + 2f, z));
                scenery.Run(1.2f);

                //A ball on a slope stands off it along the slope's normal: further straight up the steeper it is. On the
                //rake it has crept a little way down by now, so the surface is taken where the ball is
                Vec3 at = ball.BallReference.Pose.Position;
                float r = MathF.Sqrt(at.X * at.X + at.Z * at.Z);
                float under = slopeOfIt > 0f ? floorY + seats.RowRise + (r - seats.InnerRadius) * slopeOfIt : surfaceY;
                float expected = under + RADIUS * MathF.Sqrt(1f + slopeOfIt * slopeOfIt);

                Assert.True(MathF.Abs(at.Y - expected) < 0.06f, FormattableString.Invariant(
                    $"{what}: a ball let go at radius {radius:0.0} lies at {at.Y:0.00}, {at.Y - expected:+0.00;-0.00} off where the tent is drawn"));
            }

            float clear = entrance + MathF.PI * 0.5f;
            Lies(30f, 0.4f, floorY, 0f, "the sawdust");
            Lies(ring.CurbRadius + ring.CurbThickness * 0.5f, 1.3f, floorY + ring.CurbHeight, 0f, "the curb's top");
            Lies(47f, 2.2f, floorY, 0f, "between the curb and the seats");
            Lies(70f, entrance, floorY, 0f, "the performers' entrance");
            Lies(60f, clear, 0f, slope, "the seats' rake");
            Lies(86f, clear + 2f, 0f, slope, "the rake's back rows");
        }

        /// <summary>
        /// Every tower box whose roof stands over the kill plane is a box of the outline, its top the roof and the
        /// cornice over it, and a city wholly under that height has no outline at all (a host builds nothing for it).
        /// </summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void ACitysOutlineIsItsTowersOverTheKillPlane(bool neon)
        {
            City city = (neon ? Neon : Day).Value;

            int over = 0;
            float highest = float.MinValue;
            for (int b = 0; b < city.TowerCount; b++)
            {
                XMatrix world = city.Buildings[b].World;
                float roof = world.M42 + world.M22 * 0.5f + city.RoofRise(b);
                highest = MathF.Max(highest, roof);
                if (roof > KILL_PLANE_Y) over++;
            }

            SceneSolids solids = SceneSolids.City(city, KILL_PLANE_Y);
            Assert.True(over > 500, $"only {over} towers stand over the kill plane: not the city the game draws");
            Assert.Equal(over, solids.Boxes.Length);
            Assert.Null(solids.Ground);

            //Each box is its tower as drawn, a unit box under the instance's matrix: where it stands, how wide it is both
            //ways and where its foot is. The boxes come in the towers' order. (Seen to fail with the box half as wide.)
            int next = 0;
            for (int b = 0; b < city.TowerCount; b++)
            {
                XMatrix world = city.Buildings[b].World;
                if (world.M42 + world.M22 * 0.5f + city.RoofRise(b) <= KILL_PLANE_Y) continue;

                SolidBox box = solids.Boxes[next++];
                bool asDrawn = MathF.Abs(box.Centre.X - world.M41) < 1e-3f && MathF.Abs(box.Centre.Z - world.M43) < 1e-3f
                    && MathF.Abs(box.Size.X - world.M11) < 1e-3f && MathF.Abs(box.Size.Z - world.M33) < 1e-3f
                    && MathF.Abs(box.Centre.Y - box.Size.Y * 0.5f - (world.M42 - world.M22 * 0.5f)) < 1e-3f;
                Assert.True(asDrawn, FormattableString.Invariant(
                    $"tower {b}'s box is {box.Size.X:0.00} by {box.Size.Z:0.00} at ({box.Centre.X:0.0}, {box.Centre.Z:0.0}), and it is drawn {world.M11:0.00} by {world.M33:0.00} at ({world.M41:0.0}, {world.M43:0.0})"));
            }

            float top = float.MinValue;
            foreach (SolidBox box in solids.Boxes) top = MathF.Max(top, box.Centre.Y + box.Size.Y * 0.5f);
            Assert.Equal(highest, top, 3);

            Assert.Null(SceneSolids.City(city, highest + 1f));
        }

        //The city's boxes by how near the axis their middles stand
        private static SolidBox[] NearestTowers(SceneSolids solids, int count)
        {
            SolidBox[] boxes = solids.Boxes.ToArray();
            Array.Sort(boxes, (a, b) => (a.Centre.X * a.Centre.X + a.Centre.Z * a.Centre.Z).CompareTo(b.Centre.X * b.Centre.X + b.Centre.Z * b.Centre.Z));
            return boxes[..Math.Min(count, boxes.Length)];
        }

        //How deep inside a box a point is: the least of its distances to the six faces, negative outside
        private static float Inside(SolidBox box, Vec3 at) => MathF.Min(MathF.Min(
            box.Size.X * 0.5f - MathF.Abs(at.X - box.Centre.X), box.Size.Y * 0.5f - MathF.Abs(at.Y - box.Centre.Y)),
            box.Size.Z * 0.5f - MathF.Abs(at.Z - box.Centre.Z));

        /// <summary>
        /// A shot at a tower stops on its face: fired from the island's side at the nearest towers of both cities, near
        /// the roof and lower down, straight at the middle and off it, at the gun's speed and slower, no ball's centre is
        /// ever inside the tower. The failing branch is built every run: the same shots in a world with no towers are
        /// inside them.
        /// </summary>
        [Theory]
        [InlineData("city")]
        [InlineData("neon")]
        public void AShotAtATowerStopsOnItsFace(string scene)
        {
            SceneSolids solids = Solids(scene);

            (int Fired, int Through, float Deepest) Fire(Scenery scenery, int towers)
            {
                int fired = 0, through = 0;
                float deepest = float.MinValue;

                foreach (SolidBox box in NearestTowers(solids, towers))
                {
                    float top = box.Centre.Y + box.Size.Y * 0.5f, low = MathF.Max(box.Centre.Y - box.Size.Y * 0.5f, KILL_PLANE_Y + 2f);
                    float r = MathF.Sqrt(box.Centre.X * box.Centre.X + box.Centre.Z * box.Centre.Z);
                    Vec3 inward = new(-box.Centre.X / r, 0f, -box.Centre.Z / r), aside = new(-inward.Z, 0f, inward.X);

                    foreach (float y in new[] { top - 1.5f, (top + low) * 0.5f })
                        foreach (float off in new[] { 0f, 0.3f })
                            foreach (float speed in new[] { ShotRig.SHOOT_SPEED, 120f })
                            {
                                Vec3 target = new Vec3(box.Centre.X, y, box.Centre.Z) + aside * off * MathF.Min(box.Size.X, box.Size.Z);
                                Vec3 muzzle = target + inward * (box.Size.Length() * 0.5f + 12f) + new Vec3(0f, 1.5f, 0f);

                                float deep = float.MinValue;
                                Fly(scenery, muzzle, Vec3.Normalize(target - muzzle) * speed, 1.5f, at =>
                                {
                                    deep = MathF.Max(deep, Inside(box, at));
                                    return false;
                                });

                                fired++;
                                deepest = MathF.Max(deepest, deep);
                                if (deep > 0.05f) through++;
                            }
                }

                return (fired, through, deepest);
            }

            using (Scenery scenery = new(solids))
            {
                (int fired, int through, float deepest) = Fire(scenery, 40);
                Assert.True(through == 0, FormattableString.Invariant(
                    $"{scene}: {through} of {fired} shots had their centre inside a tower, the deepest by {deepest:0.00}"));
            }

            //A lone box far off stands in for "a scene with an outline": the towers themselves are not there
            SolidBox away = new(new XVec3(5000f, 0f, 0f), XVec3.One);
            using Scenery bare = new(new SceneSolids(null, float.PositiveInfinity, new[] { away }, null, null));
            (int shots, int inside, _) = Fire(bare, 3);
            Assert.Equal(shots, inside);
        }

        /// <summary>
        /// A ball let go over a tower's roof lies on the roof as the city draws it: a radius over the tower box's own top
        /// and the cornice's slab on it (<see cref="City.RoofRise"/>), on the nearest towers of both cities, crowned ones
        /// among them. The roofs are read off the city, not off the outline. Seen to fail with the cornice left out of
        /// the box's height.
        /// </summary>
        [Theory]
        [InlineData("city")]
        [InlineData("neon")]
        public void ABallLetGoOverARoofLiesOnIt(string scene)
        {
            City city = (scene == "neon" ? Neon : Day).Value;
            using Scenery scenery = new(Solids(scene));

            float Roof(int b) => city.Buildings[b].World.M42 + city.Buildings[b].World.M22 * 0.5f + city.RoofRise(b);

            var nearest = new List<int>();
            for (int b = 0; b < city.TowerCount; b++)
                if (Roof(b) > KILL_PLANE_Y + 2f) nearest.Add(b);
            nearest.Sort((a, b) => Flat(city.Buildings[a].World).CompareTo(Flat(city.Buildings[b].World)));

            //A setback tower is boxes stood on boxes: the roofs asked are the ones nothing else stands on or over
            var roofs = new List<int>();
            int crowned = 0;
            foreach (int b in nearest.GetRange(0, Math.Min(80, nearest.Count)))
            {
                XMatrix own = city.Buildings[b].World;
                bool open = true;
                for (int other = 0; other < city.TowerCount && open; other++)
                {
                    XMatrix its = city.Buildings[other].World;
                    open = other == b || Roof(other) <= Roof(b)
                        || MathF.Abs(its.M41 - own.M41) >= its.M11 * 0.5f + 1f || MathF.Abs(its.M43 - own.M43) >= its.M33 * 0.5f + 1f;
                }

                if (!open) continue;
                roofs.Add(b);
                if (city.RoofRise(b) > 0f) crowned++;
            }

            Assert.True(roofs.Count >= 15, $"only {roofs.Count} of the nearest roofs are open to the sky");
            Assert.True(crowned >= 3, $"only {crowned} of the {roofs.Count} roofs asked wear a cornice: its slab is not in the check");

            var balls = new PhysicsBall[roofs.Count];
            for (int t = 0; t < roofs.Count; t++)
                balls[t] = scenery.Loose(new Vec3(city.Buildings[roofs[t]].World.M41, Roof(roofs[t]) + 2f, city.Buildings[roofs[t]].World.M43));

            scenery.Run(1.5f);

            for (int t = 0; t < roofs.Count; t++)
            {
                float y = balls[t].BallReference.Pose.Position.Y;
                Assert.True(MathF.Abs(y - Roof(roofs[t]) - RADIUS) < 0.03f, FormattableString.Invariant(
                    $"{scene}: a ball let go over the roof at {Roof(roofs[t]):0.00} lies at {y:0.00}"));
            }
        }

        //How far from the axis an instance's middle stands
        private static float Flat(XMatrix world) => MathF.Sqrt(world.M41 * world.M41 + world.M43 * world.M43);

        /// <summary>
        /// Shots fired in the cavern from the gun's ring, all round and from flat to nearly straight up, stay in the
        /// hall: none is ever outside the rock's shell above the kill plane. The lake holds nothing up: a ball that
        /// comes down in it goes under (WaterTests). The failing branch is built every run: the same shots with no rock leave.
        /// </summary>
        [Fact]
        public void TheCavernHoldsWhatIsFiredInIt()
        {
            using (Scenery scenery = new(Solids("cavern"), floor: true))
                Assert.Equal(0, FireInTheHall(scenery, 12, 3f));

            SolidBox away = new(new XVec3(5000f, 0f, 0f), XVec3.One);
            using Scenery bare = new(new SceneSolids(null, float.PositiveInfinity, new[] { away }, null, null), floor: true);
            Assert.True(FireInTheHall(bare, 2, 3f) > 20, "shots in a hall with no rock did not leave: the check above sees nothing");
        }

        /// <summary>
        /// The same of the cavern as the Potato path draws it (#1345, <see cref="PotatoBackdrop.CavernSolidsOf"/>): its own
        /// coarse rock, a shell of 18 cells a face (<see cref="CavernGeometry.Detail.Potato"/>), holds what is fired in it,
        /// none of it ever further outside the true shell than the coarse one strays from it (one shot in 240 is held between
        /// 6 and 7 units out, where a facet bridges a hollow of the true rock). Seen to fail with the rock's triangles met
        /// from behind (217 shots left).
        /// </summary>
        [Fact]
        public void TheCavernOnThePotatoPathHoldsWhatIsFiredInIt()
        {
            using Scenery scenery = new(PotatoBackdrop.CavernSolidsOf(Hall.Value), floor: true);
            Assert.Equal(0, FireInTheHall(scenery, 12, POTATO_SHELL_STRAY));
        }

        //How far outside the true shell the Potato path's coarse one holds a shot: measured 6 to 7, and a unit over
        private const float POTATO_SHELL_STRAY = 8f;

        //Shots from the gun's ring, all round and from flat to nearly straight up, in pairs of speeds: how many are ever
        //outside the hall's shell by more than outside over the kill plane
        private static int FireInTheHall(Scenery scenery, int bearings, float outside)
        {
            CavernChamber hall = Hall.Value;
            {
                int left = 0;
                float[] elevations = { -5f, 0f, 5f, 10f, 20f, 30f, 45f, 60f, 70f, 80f };

                for (int b = 0; b < bearings; b++)
                    foreach (float elevation in elevations)
                        foreach (float speed in new[] { ShotRig.SHOOT_SPEED, 120f })
                        {
                            float bearing = (b + 0.37f) / bearings * MathF.Tau, e = elevation * MathF.PI / 180f;
                            Vec3 muzzle = new(MathF.Cos(bearing) * 18f, -6.5f, MathF.Sin(bearing) * 18f);
                            float heading = bearing + MathF.PI + 0.21f * (b % 3 - 1);
                            Vec3 direction = new(MathF.Cos(heading) * MathF.Cos(e), MathF.Sin(e), MathF.Sin(heading) * MathF.Cos(e));

                            //Outside the shell by more than the collider's own facets and a ball's radius stray from it
                            bool gone = false;
                            Fly(scenery, muzzle, direction * speed, 6f, at =>
                                (gone = at.Y > KILL_PLANE_Y + 1f && !hall.InsideShell(new XVec3(at.X, at.Y, at.Z), -outside)) || at.Y < KILL_PLANE_Y);
                            if (gone) left++;
                        }

                return left;
            }
        }

        /// <summary>
        /// The cavern's collider stands where its rock is drawn: along rays from the hall's middle the collider is met
        /// no more than a little past the shell the pass and the mesh are built from, and rarely that, and the middle of
        /// the rays meets it on the shell (the median within 0.3, three rays in four no more than 1 short of it: it is
        /// met well short only where a column, a stalactite, a crystal or the bed stands in the way, the far tail). The
        /// figures hold <see cref="CavernSolids.SHELL_CELLS"/>: seen to fail at half of it, where one ray in twenty met
        /// the collider 0.87 or more behind the rock, and with the shell drawn in by a hundredth, where the middle ray
        /// met it short of the rock.
        /// </summary>
        [Fact]
        public void TheCavernsRockStandsWhereItIsDrawn()
        {
            CavernChamber hall = Hall.Value;
            using Scenery scenery = new(Solids("cavern"));

            Random random = new(5);
            var behind = new List<float>();
            int nothing = 0;

            for (int i = 0; i < 4000; i++)
            {
                double azimuth = random.NextDouble() * Math.Tau, y = random.NextDouble() * 1.1 - 0.12;
                double level = Math.Sqrt(Math.Max(0.0, 1.0 - y * y));
                XVec3 u = XVec3.Normalize(new XVec3((float)(Math.Cos(azimuth) * level), (float)y, (float)(Math.Sin(azimuth) * level)));

                //The shell is cut away under the lake, where the kill plane has the ball first
                float shell = hall.ShellRadius(u);
                if (hall.Centre.Y + u.Y * shell < hall.WaterY - CavernSolids.SHELL_UNDER_WATER + 1f) continue;

                float? met = Ray(scenery, hall.Centre, u, shell + 60f);
                if (met == null) nothing++;
                else behind.Add(met.Value - shell);
            }

            behind.Sort();
            Assert.True(behind.Count > 3000, $"only {behind.Count} rays were cast at the rock");
            Assert.Equal(0, nothing);
            Assert.True(behind[behind.Count * 19 / 20] < 0.6f, FormattableString.Invariant(
                $"one ray in twenty meets the collider {behind[behind.Count * 19 / 20]:0.00} or more behind the rock"));
            Assert.True(behind[^1] < 3f, FormattableString.Invariant($"the collider stands {behind[^1]:0.00} behind the rock at its worst"));

            //And the other way: the collider does not stand in front of the rock either. The far tail is the formations in
            //the way (one ray in twenty meets one 11 or more short of the shell); the middle of the rays is the rock itself
            float median = behind[behind.Count / 2], quarter = behind[behind.Count / 4];
            Assert.True(MathF.Abs(median) < 0.3f && quarter > -1f, FormattableString.Invariant(
                $"the middle ray meets the collider {median:+0.00;-0.00} from the rock and one in four {quarter:+0.00;-0.00} or more short of it"));
        }

        /// <summary>
        /// The cavern's dry bed stands where it is drawn: under every point of the fine drawn grid that stands clear of
        /// the water inside the hall there is a collider, and none more than 0.6 under the bed (a ball's radius, about:
        /// the island's cells are cut on points of their own). Where something is met well over the bed, a column, a
        /// crystal or the wall's lean stands there, and that is a few points in a hundred. Seen to fail with the shore
        /// left at <see cref="CavernSolids.BED_CELLS"/> a side, every other fine point, where the rubble stood 1.54 over
        /// the facets, and with the islands' cells cut one time fewer (1.08).
        /// </summary>
        [Fact]
        public void TheCavernsDryBedStandsWhereItIsDrawn()
        {
            CavernChamber hall = Hall.Value;
            using Scenery scenery = new(Solids("cavern"));

            int fine = CavernGeometry.Detail.Fine.FloorCells;
            float extent = CavernGeometry.BedExtent(hall), cell = 2f * extent / fine;

            const float OVER = 1.5f;

            int asked = 0, missing = 0, covered = 0;
            float deepest = 0f;
            for (int j = 0; j <= fine; j++)
                for (int i = 0; i <= fine; i++)
                {
                    float x = -extent + i * cell, z = -extent + j * cell;
                    if (MathF.Sqrt(x * x + z * z) > hall.WallAtWater(x, z) - 1f) continue;

                    float bed = hall.FloorHeight(x, z);
                    if (bed < hall.WaterY + 0.5f) continue;

                    XVec3 over = new(x, bed + OVER, z);
                    if (!hall.InsideShell(over, 0.5f)) continue;

                    asked++;
                    float? met = Ray(scenery, over, XVec3.Down, 8f);
                    if (met == null) missing++;
                    else if (met.Value < OVER - 0.6f) covered++;
                    else deepest = MathF.Max(deepest, met.Value - OVER);
                }

            Assert.True(asked > 150, $"only {asked} points of the fine bed stand dry: not the hall the game draws");
            Assert.True(missing == 0, $"{missing} of {asked} dry points of the bed have no collider under them");
            Assert.True(deepest < 0.6f, FormattableString.Invariant($"the collider lies {deepest:0.00} under the bed at its worst over {asked} dry points"));
            Assert.True(covered < asked / 10, $"{covered} of {asked} dry points of the bed have something standing well over them");
        }

        /// <summary>
        /// A ball let go over the cavern's dry bed (its beaches and its islands) lies on it or rolls down it into the
        /// lake: at no step is it under bed that stands dry, and some still lie on it at the end. Most of the bed is
        /// steeper than the ground holds a ball on (52 of the 56 places over 15°, <see cref="SceneColliders.ROLLING_RESISTANCE"/>),
        /// so most roll on down into the water, as they should (#1347): 20 of 56 lay on the rock after three seconds, in
        /// its own hollows. Seen to fail with the bed's triangles wound to be met from below (every ball went through).
        /// </summary>
        [Fact]
        public void ABallLetGoOverTheCavernsDryBedLiesOnIt()
        {
            CavernChamber hall = Hall.Value;
            using Scenery scenery = new(Solids("cavern"));

            //Dry by a clear margin, and in the hall's own air: the beaches lie along the wall's foot
            bool Dry(float x, float z) =>
                hall.FloorHeight(x, z) > hall.WaterY + 1.5f && hall.InsideShell(new XVec3(x, hall.FloorHeight(x, z) + 2.5f, z), 2f);

            //Over the rock islands, and along the wall's foot round the hall
            foreach (CavernOutcrop island in hall.Outcrops)
                for (int i = 0; i < 6; i++)
                {
                    float x = island.Centre.X + 0.35f * island.Radius * MathF.Cos(i * 1.047f), z = island.Centre.Y + 0.35f * island.Radius * MathF.Sin(i * 1.047f);
                    if (Dry(x, z)) scenery.Loose(new Vec3(x, hall.FloorHeight(x, z) + 2f, z));
                }

            for (int b = 0; b < 180; b++)
                foreach (float inside in new[] { 1.5f, 4f })
                {
                    float bearing = b / 180f * MathF.Tau;
                    float wall = hall.WallAtWater(MathF.Cos(bearing), MathF.Sin(bearing)) - inside;
                    float x = wall * MathF.Cos(bearing), z = wall * MathF.Sin(bearing);
                    if (Dry(x, z)) scenery.Loose(new Vec3(x, hall.FloorHeight(x, z) + 2f, z));
                }

            Assert.True(scenery.Balls.Count >= 30, $"only {scenery.Balls.Count} places of the bed are dry: not the hall the game draws");

            float deepest = 0f;
            scenery.Run(3f, () =>
            {
                foreach (PhysicsBall ball in scenery.Balls)
                {
                    Vec3 at = ball.BallReference.Pose.Position;
                    if (Dry(at.X, at.Z)) deepest = MathF.Max(deepest, hall.FloorHeight(at.X, at.Z) - at.Y);
                }
            });

            Assert.True(deepest < 0.6f, FormattableString.Invariant($"a ball's centre was {deepest:0.00} under bed that stands dry ({scenery.Balls.Count} balls, {scenery.Colliders.Triangles} triangles)"));

            int lying = 0;
            foreach (PhysicsBall ball in scenery.Balls)
                if (ball.BallReference.Pose.Position.Y > hall.WaterY) lying++;
            Assert.True(lying >= scenery.Balls.Count / 5, $"only {lying} of {scenery.Balls.Count} balls stayed out of the lake");
        }

        //A drawn spruce's lowest skirt: its edge's radius and height, off the whorl plan the boughs and the lathe are both
        //built on
        private static (float Radius, float Y) LowestSkirt(SpruceWhorlPlan plan)
        {
            int lowest = 0;
            for (int tier = 1; tier < plan.SkirtHeights.Count; tier++)
                if (plan.SkirtHeights[tier] < plan.SkirtHeights[lowest]) lowest = tier;

            return (plan.SkirtRadii[lowest], plan.SkirtHeights[lowest]);
        }

        //The least a drawn spruce is to a ball, at a height in its own units: the cone from its lowest skirt's edge to its
        //tip and, on a spruce clothed to the ground, that edge's radius under it. From the plan and not from
        //ForestSolids.Outline, so an outline that took the wrong skirt, or half of one, stands inside it
        private static float CrownRadius(SpruceWhorlPlan plan, float y, bool clothed)
        {
            (float radius, float edge) = LowestSkirt(plan);
            if (y >= plan.Top) return 0f;
            if (y < edge) return clothed ? radius : 0f;
            return radius * (plan.Top - y) / (plan.Top - edge);
        }

        //The collider's own outline at a height in its own units: its rings, the tip over them, and a clothed one's skirt
        //under them. Where it stands outside the cone above (a broad upper skirt), the triangles are held to it as well
        private static float OutlineRadius((float Radius, float Y)[] outline, float top, float y, bool clothed)
        {
            if (y >= top) return 0f;
            if (y < outline[0].Y) return clothed ? outline[0].Radius : 0f;

            for (int ring = 0; ring + 1 < outline.Length; ring++)
                if (y < outline[ring + 1].Y)
                    return outline[ring].Radius + (outline[ring + 1].Radius - outline[ring].Radius) * (y - outline[ring].Y) / (outline[ring + 1].Y - outline[ring].Y);

            (float radius, float from) = outline[^1];
            return radius * (top - y) / (top - from);
        }

        //The aurora's spruces by how near the axis they stand: where, how large, and which of the six
        private static List<(XVec3 At, float Scale, int Variant, XMatrix World)> NearestSpruces(int count)
        {
            var trees = new List<(XVec3 At, float Scale, int Variant, XMatrix World)>();
            ForestScatter wood = Wood.Value;

            for (int v = 0; v < wood.Conifers.Length; v++)
                foreach (ModelInstance tree in wood.Conifers[v])
                    trees.Add((tree.World.Translation, new XVec3(tree.World.M11, tree.World.M12, tree.World.M13).Length(), v, tree.World));

            trees.Sort((a, b) => (a.At.X * a.At.X + a.At.Z * a.At.Z).CompareTo(b.At.X * b.At.X + b.At.Z * b.At.Z));
            return trees.GetRange(0, Math.Min(count, trees.Count));
        }

        /// <summary>
        /// The wood's outline is every spruce, snag, boulder and stump the planting stands on every tier: a crown of
        /// <see cref="ForestSolids.CROWN_SIDES"/> sides a spruce (with a skirt down to the ground on a clothed one, and a
        /// stem's cylinder under a stand's), and a cylinder for each of the rest.
        /// </summary>
        [Fact]
        public void TheWoodsOutlineIsItsPlanting()
        {
            ForestScatter wood = Wood.Value;
            (List<SolidCylinder> cylinders, SolidSurface crowns) = ForestSolids.Of(wood, AuroraConfig.Terrain, fine: false, deadWood: false);

            int clothed = 0, stand = 0, others = 0, triangles = 0;
            for (int v = 0; v < wood.Conifers.Length; v++)
            {
                ForestScatterRenderer.SpruceVariant variant = ForestScatterRenderer.CONIFER_VARIANTS[v];
                SpruceWhorlPlan plan = ForestScatterRenderer.PlanOf(AuroraConfig.Terrain.Trees, variant).Plan;
                (float Radius, float Y)[] outline = ForestSolids.Outline(plan);
                int rings = outline.Length;

                //The outline's foot is the drawn lowest skirt's edge, and any ring over it is a skirt of the plan
                Assert.Equal(LowestSkirt(plan), outline[0]);
                for (int ring = 1; ring < rings; ring++)
                {
                    bool aSkirt = false;
                    for (int tier = 0; tier < plan.SkirtRadii.Count; tier++)
                        aSkirt |= plan.SkirtRadii[tier] == outline[ring].Radius && plan.SkirtHeights[tier] == outline[ring].Y;
                    Assert.True(aSkirt, $"spruce {v}'s outline has a ring that is no skirt of its plan");
                }

                if (variant.Stand) stand += wood.Conifers[v].Length;
                else clothed += wood.Conifers[v].Length;

                //The tip's fan, two triangles a side for each ring under it, and two more a side for a clothed one's skirt
                triangles += wood.Conifers[v].Length * ForestSolids.CROWN_SIDES * (1 + 2 * (rings - 1) + (variant.Stand ? 0 : 2));
            }

            foreach (ModelInstance[] kind in wood.Snags) others += kind.Length;
            foreach (ModelInstance[] kind in wood.Rocks) others += kind.Length;
            foreach (ModelInstance[] kind in wood.Stumps) others += kind.Length;

            Assert.Equal(AuroraConfig.Terrain.Trees.Count, clothed + stand);
            Assert.True(stand > 100 && others > 100, $"{stand} spruces of a stand and {others} snags, boulders and stumps: not the wood the game draws");
            Assert.Equal(triangles, crowns.Count);
            Assert.Equal(stand + others, cylinders.Count);
        }

        /// <summary>
        /// No snag, boulder or stump of the wood collides as more than the mesh it stands for, nor as much less: each
        /// cylinder is no wider than its mesh's radius and its top no higher than its mesh's (or a ball stops in the air
        /// beside it), and at least half of each (or a ball sinks into it). Against the figures the meshes are built
        /// with (<see cref="ForestScatterRenderer"/>'s shape tables on the config), since a mesh needs a device: how a
        /// share sits on the drawn thing is the Testbed's picture.
        /// </summary>
        [Fact]
        public void TheWoodsCylindersStandWithinWhatIsDrawn()
        {
            ForestScatter wood = Wood.Value;
            ForestSceneConfig config = AuroraConfig.Terrain;
            (List<SolidCylinder> cylinders, _) = ForestSolids.Of(wood, config, fine: false, deadWood: false);

            //The stems of the stands come first, one a spruce
            int at = 0;
            for (int v = 0; v < wood.Conifers.Length; v++)
                if (ForestScatterRenderer.CONIFER_VARIANTS[v].Stand) at += wood.Conifers[v].Length;

            int held = 0;
            void Hold(ModelInstance[][] kinds, Func<int, (float Radius, float Height)> mesh, string what)
            {
                for (int v = 0; v < kinds.Length; v++)
                    foreach (ModelInstance instance in kinds[v])
                    {
                        SolidCylinder cylinder = cylinders[at++];
                        (float radius, float height) = mesh(v);

                        //In the instance's own frame, which is the mesh's: its top's height, and its radius by the scale
                        XMatrix own = XMatrix.Invert(instance.World);
                        float top = XVec3.Transform(cylinder.Centre + cylinder.Axis * (cylinder.Length * 0.5f), own).Y;
                        float wide = cylinder.Radius / new XVec3(instance.World.M11, instance.World.M12, instance.World.M13).Length();

                        Assert.True(wide <= radius * 1.001f && wide >= radius * 0.5f && top <= height * 1.001f && top >= height * 0.5f,
                            FormattableString.Invariant($"a {what} of kind {v} collides {wide:0.00} wide and {top:0.00} high, and its mesh is {radius:0.00} wide and {height:0.00} high"));
                        held++;
                    }
            }

            Hold(wood.Snags, v => (config.Snags.Radius * ForestScatterRenderer.SNAG_SHAPES[v].Y, config.Snags.Length * ForestScatterRenderer.SNAG_SHAPES[v].X), "snag");
            Hold(wood.Rocks, v => (config.Rocks.Radius * ForestScatterRenderer.ROCK_SHAPES[v].X, config.Rocks.Height * ForestScatterRenderer.ROCK_SHAPES[v].Y), "boulder");
            Hold(wood.Stumps, v => (config.Stumps.Radius * ForestScatterRenderer.STUMP_SHAPES[v].X, config.Stumps.Height * ForestScatterRenderer.STUMP_SHAPES[v].Y), "stump");

            Assert.Equal(cylinders.Count, at);
            Assert.True(held > 100, $"only {held} snags, boulders and stumps: not the wood the game draws");
        }

        /// <summary>
        /// A shot at a spruce stops on its crown: fired at the nearest spruces from the island's side, at four heights
        /// of the crown, at the stem and beside it, at three speeds, no ball's centre is ever inside the drawn crown (the
        /// cone from the whorl plan's lowest skirt to its tip, in six flat sides, and the collider's own outline where a
        /// broad upper skirt stands outside that), asked where each step's flight passed nearest the stem. Seen to fail
        /// with the outline taken at half the skirt's radius. The failing branch is built every run: with the snow alone most of the same shots are inside it.
        /// </summary>
        [Fact]
        public void AShotAtASpruceStopsOnItsCrown()
        {
            (int Fired, int Through, float Deepest) Fire(Scenery scenery, int count)
            {
                int fired = 0, through = 0;
                float deepest = float.MinValue;

                foreach ((XVec3 at, float scale, int v, XMatrix world) in NearestSpruces(count))
                {
                    //A spruce leans a little: the flight is asked in the tree's own frame
                    XMatrix own = XMatrix.Invert(world);
                    SpruceWhorlPlan plan = ForestScatterRenderer.PlanOf(AuroraConfig.Terrain.Trees, ForestScatterRenderer.CONIFER_VARIANTS[v]).Plan;
                    (float Radius, float Y)[] outline = ForestSolids.Outline(plan);
                    bool clothed = !ForestScatterRenderer.CONIFER_VARIANTS[v].Stand;
                    float r = MathF.Sqrt(at.X * at.X + at.Z * at.Z);
                    Vec3 inward = new(-at.X / r, 0f, -at.Z / r), aside = new(-inward.Z, 0f, inward.X);

                    foreach (float share in new[] { 0.05f, 0.25f, 0.5f, 0.8f })
                        foreach (float off in new[] { 0f, 0.6f })
                            foreach (float speed in new[] { ShotRig.SHOOT_SPEED, 120f, 40f })
                            {
                                float height = plan.BaseY + share * (plan.Top - plan.BaseY);
                                Vec3 target = new Vec3(at.X, at.Y + height * scale, at.Z) + aside * off * plan.Envelope(height) * scale;
                                Vec3 muzzle = target + inward * 14f + new Vec3(0f, 2f, 0f);

                                //Where the flight came nearest the stem between two steps, against the outline there: its six
                                //sides' flats stand at 0.866 of its rings
                                float deep = float.MinValue;
                                XVec3 before = XVec3.Transform(new XVec3(muzzle.X, muzzle.Y, muzzle.Z), own);
                                Fly(scenery, muzzle, Vec3.Normalize(target - muzzle) * speed, 2f, p =>
                                {
                                    XVec3 now = XVec3.Transform(new XVec3(p.X, p.Y, p.Z), own), step = now - before;
                                    float along = step.X * step.X + step.Z * step.Z;
                                    float t = along < 1e-9f ? 0f : Math.Clamp(-(before.X * step.X + before.Z * step.Z) / along, 0f, 1f);
                                    XVec3 nearest = before + step * t;
                                    before = now;

                                    float off = MathF.Sqrt(nearest.X * nearest.X + nearest.Z * nearest.Z);
                                    float crown = MathF.Max(CrownRadius(plan, nearest.Y, clothed), OutlineRadius(outline, plan.Top, nearest.Y, clothed));
                                    deep = MathF.Max(deep, (crown * 0.866f - off) * scale);
                                    return false;
                                });

                                fired++;
                                deepest = MathF.Max(deepest, deep);
                                if (deep > 0.1f) through++;
                            }
                }

                return (fired, through, deepest);
            }

            using (Scenery scenery = new(Solids("aurora")))
            {
                (int fired, int through, float deepest) = Fire(scenery, 40);
                Assert.True(through == 0, FormattableString.Invariant(
                    $"{through} of {fired} shots had their centre deep inside a spruce's crown, the deepest by {deepest:0.00}"));
            }

            AuroraMoundMap mounds = AuroraMoundMap.Bake(Wood.Value, AuroraConfig);
            using Scenery bare = new(SceneSolids.Aurora((x, z) => TerrainMirror.Aurora(x, z, AuroraConfig, mounds)));
            (int shots, int inside, _) = Fire(bare, 3);
            Assert.True(inside > shots / 2, $"only {inside} of {shots} shots at spruces that are not there went inside them: the check above sees nothing");
        }

        /// <summary>
        /// A ball let go over a clothed spruce's tip comes down the crown and lies on the snow beside the tree, at its
        /// skirt's edge, not under it. (This one holds with the skirt's own band left off, since nothing rolls a ball
        /// inwards: <see cref="ABallRolledAtASpruceStopsAtItsSkirt"/> is the band's test.)
        /// </summary>
        [Fact]
        public void ABallLetGoOverASpruceLiesBesideIt()
        {
            using Scenery scenery = new(Solids("aurora"));
            var let = new List<(PhysicsBall Ball, XVec3 At, float Skirt)>();

            foreach ((XVec3 at, float scale, int v, _) in NearestSpruces(40))
            {
                ForestScatterRenderer.SpruceVariant variant = ForestScatterRenderer.CONIFER_VARIANTS[v];
                if (variant.Stand) continue;

                SpruceWhorlPlan plan = ForestScatterRenderer.PlanOf(AuroraConfig.Terrain.Trees, variant).Plan;
                let.Add((scenery.Loose(new Vec3(at.X + 0.3f, at.Y + plan.Top * scale + 1f, at.Z + 0.2f)), at,
                    LowestSkirt(plan).Radius * scale));
            }

            Assert.True(let.Count >= 15, $"only {let.Count} of the nearest spruces are clothed to the ground");
            scenery.Run(8f);

            foreach ((PhysicsBall ball, XVec3 at, float skirt) in let)
            {
                Vec3 p = ball.BallReference.Pose.Position;
                float off = MathF.Sqrt((p.X - at.X) * (p.X - at.X) + (p.Z - at.Z) * (p.Z - at.Z));

                Assert.True(off > skirt * 0.866f, FormattableString.Invariant(
                    $"a ball let go over a spruce lies {off:0.00} from its stem, inside its skirt of {skirt:0.00}"));
                Assert.True(scenery.Clearance(ball) < 1.5f && p.Y > KILL_PLANE_Y, FormattableString.Invariant(
                    $"a ball let go over a spruce is {scenery.Clearance(ball):0.00} over the snow at {p.Y:0.0}"));
            }
        }

        /// <summary>
        /// A ball rolled along the snow at a clothed spruce's stem stops at its skirt and never comes under the tree: the
        /// crown's outline is carried down from its lowest skirt's edge into the ground, where the drawn boughs hang to
        /// the snow. Seen to fail with that band left off: the balls ran in under the crown, through the stem (a clothed
        /// spruce has no cylinder of its own) and out the other side.
        /// </summary>
        [Fact]
        public void ABallRolledAtASpruceStopsAtItsSkirt()
        {
            using Scenery scenery = new(Solids("aurora"));
            var rolled = new List<(PhysicsBall Ball, XVec3 At, float Skirt)>();

            foreach ((XVec3 at, float scale, int v, _) in NearestSpruces(40))
            {
                ForestScatterRenderer.SpruceVariant variant = ForestScatterRenderer.CONIFER_VARIANTS[v];
                if (variant.Stand) continue;

                float skirt = LowestSkirt(ForestScatterRenderer.PlanOf(AuroraConfig.Terrain.Trees, variant).Plan).Radius * scale;

                //From the island's side, along the snow, fast enough to reach the stem against the snow's drag
                float bearing = MathF.Atan2(at.Z, at.X), from = MathF.Sqrt(at.X * at.X + at.Z * at.Z) - skirt - 2.5f;
                float x = from * MathF.Cos(bearing), z = from * MathF.Sin(bearing);
                rolled.Add((scenery.Loose(new Vec3(x, scenery.Solids.Ground(x, z) + RADIUS + 0.05f, z),
                    new Vec3(MathF.Cos(bearing), 0f, MathF.Sin(bearing)) * 40f), at, skirt));
            }

            Assert.True(rolled.Count >= 15, $"only {rolled.Count} of the nearest spruces are clothed to the ground");

            float[] nearest = new float[rolled.Count];
            Array.Fill(nearest, float.MaxValue);
            scenery.Run(4f, () =>
            {
                for (int i = 0; i < rolled.Count; i++)
                {
                    Vec3 p = rolled[i].Ball.BallReference.Pose.Position;
                    XVec3 at = rolled[i].At;
                    nearest[i] = MathF.Min(nearest[i], MathF.Sqrt((p.X - at.X) * (p.X - at.X) + (p.Z - at.Z) * (p.Z - at.Z)));
                }
            });

            int reached = 0;
            for (int i = 0; i < rolled.Count; i++)
            {
                //It came to the skirt at all (or the check above saw nothing), and no further in than a side's middle
                if (nearest[i] < rolled[i].Skirt + RADIUS + 0.5f) reached++;
                Assert.True(nearest[i] > rolled[i].Skirt * 0.866f, FormattableString.Invariant(
                    $"a ball rolled at a spruce came {nearest[i]:0.00} from its stem, in under its skirt of {rolled[i].Skirt:0.00}"));
            }

            Assert.True(reached > rolled.Count / 2, $"only {reached} of {rolled.Count} balls rolled at a spruce reached its skirt");
        }

        /// <summary>
        /// A box and a cylinder stand as the instance they were taken from does: a fence's board pitched and turned as
        /// the meadow's planting turns it, a bale lying along its own length, and a snag standing in a scaled, tilted
        /// frame are each met by a ray exactly where the frame puts their faces, and not past their ends. This is where
        /// a turn applied the wrong way round shows: seen to fail with the box's turn inverted and with the cylinder's
        /// axis left upright.
        /// </summary>
        [Fact]
        public void ABoxAndACylinderStandAsTheirInstanceDoes()
        {
            //The meadow's own frame (MeadowScatter.At): a pitch about Z, a turn about Y, then where it stands
            XMatrix board = XMatrix.CreateRotationZ(0.2f) * XMatrix.CreateRotationY(1.1f) * XMatrix.CreateTranslation(60f, -10f, 35f);
            XVec3 boardCentre = new(3.2f, 1.15f, 0.12f), boardSize = new(6.6f, 2.3f, 0.35f);

            XMatrix bale = XMatrix.CreateScale(1.02f) * XMatrix.CreateRotationZ(-0.08f) * XMatrix.CreateRotationY(2.3f) * XMatrix.CreateTranslation(-50f, -12f, 70f);
            const float baleRadius = 1.6f, baleHalf = 1.44f;

            XMatrix snag = XMatrix.CreateScale(1.3f) * XMatrix.CreateRotationX(0.1f) * XMatrix.CreateRotationY(2f) * XMatrix.CreateTranslation(-70f, -12f, -20f);
            const float snagBottom = -1.5f, snagTop = 13f, snagRadius = 0.4f;

            var boards = new List<SolidBox>();
            MeadowScatter.AddBox(boards, board, boardCentre, boardSize);

            SceneSolids solids = new(null, float.PositiveInfinity, boards.ToArray(),
                new[]
                {
                    SolidCylinder.Between(XVec3.Transform(new XVec3(-baleHalf, baleRadius, 0f), bale), XVec3.Transform(new XVec3(baleHalf, baleRadius, 0f), bale), baleRadius * 1.02f),
                    SolidCylinder.Standing(snag, snagBottom, snagTop, snagRadius),
                }, null);

            using Scenery scenery = new(solids);
            Assert.Equal(3, scenery.Colliders.Statics);
            Assert.Equal(0, scenery.Colliders.Refused);

            //A ray from five units off a point of a frame, along a direction of the frame, towards it
            void Met(XMatrix frame, XVec3 local, XVec3 localOut, string what, bool there = true)
            {
                XVec3 point = XVec3.Transform(local, frame), away = XVec3.Normalize(XVec3.TransformNormal(localOut, frame));
                float? met = Ray(scenery, point + away * 5f, -away, 8f);

                if (!there)
                {
                    Assert.True(met == null, $"{what}: met at {met} where nothing stands");
                    return;
                }

                Assert.True(met != null && MathF.Abs(met.Value - 5f) < 0.02f,
                    FormattableString.Invariant($"{what}: met at {(met == null ? "nothing" : met.Value.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture))}, not at 5"));
            }

            //The board's six faces, and the air just past its end
            XVec3 half = boardSize * 0.5f;
            Met(board, boardCentre + XVec3.UnitX * half.X, XVec3.UnitX, "the board's far end");
            Met(board, boardCentre - XVec3.UnitX * half.X, -XVec3.UnitX, "the board's near end");
            Met(board, boardCentre + XVec3.UnitY * half.Y, XVec3.UnitY, "the board's top");
            Met(board, boardCentre - XVec3.UnitY * half.Y, -XVec3.UnitY, "the board's foot");
            Met(board, boardCentre + new XVec3(half.X * 0.9f, half.Y * 0.9f, half.Z), XVec3.UnitZ, "the board's face at its far top corner");
            Met(board, boardCentre + new XVec3(-half.X * 0.9f, -half.Y * 0.9f, -half.Z), -XVec3.UnitZ, "the board's back at its near low corner");
            Met(board, boardCentre + new XVec3(half.X * 1.1f, 0f, half.Z), XVec3.UnitZ, "past the board's end", there: false);

            //The bale: its two flat ends, its crest and its side near an end, and the air past the end
            XVec3 baleMiddle = new(0f, baleRadius, 0f);
            Met(bale, baleMiddle + XVec3.UnitX * baleHalf, XVec3.UnitX, "the bale's end");
            Met(bale, baleMiddle - XVec3.UnitX * baleHalf, -XVec3.UnitX, "the bale's other end");
            Met(bale, baleMiddle + XVec3.UnitY * baleRadius, XVec3.UnitY, "the bale's crest");
            Met(bale, baleMiddle + new XVec3(baleHalf * 0.9f, 0f, baleRadius), XVec3.UnitZ, "the bale's side near its end");
            Met(bale, baleMiddle + new XVec3(baleHalf * 1.1f, 0f, baleRadius), XVec3.UnitZ, "past the bale's end", there: false);

            //The snag: its top, its side at both ends, and the air over it
            Met(snag, new XVec3(0f, snagTop, 0f), XVec3.UnitY, "the snag's top");
            Met(snag, new XVec3(snagRadius, snagTop - 0.2f, 0f), XVec3.UnitX, "the snag's side at its top");
            Met(snag, new XVec3(0f, snagBottom + 0.2f, -snagRadius), -XVec3.UnitZ, "the snag's side at its foot");
            Met(snag, new XVec3(snagRadius, snagTop + 0.3f, 0f), XVec3.UnitX, "over the snag's top", there: false);
        }

        /// <summary>
        /// What is far waits its turn, nearest first: with the world come the boxes and the surface inside
        /// <see cref="SceneColliders.BAND_RADIUS"/> and nothing else, each <see cref="SceneColliders.BuildMore"/> then adds
        /// one piece no nearer than the last, a batch of far boxes is <see cref="SceneColliders.PRIMITIVE_BATCH"/> at
        /// most, and when nothing is pending everything is there. Seen to fail with the jobs taken in the order they
        /// were queued.
        /// </summary>
        [Fact]
        public void WhatIsFarWaitsItsTurnNearestFirst()
        {
            const int NEAR_BOXES = 7, FAR_BOXES = 600;

            var boxes = new List<SolidBox>();
            for (int i = 0; i < NEAR_BOXES; i++) boxes.Add(new SolidBox(new XVec3(40f + i * 4f, 0f, 10f), new XVec3(2f)));
            for (int i = 0; i < FAR_BOXES; i++) boxes.Add(new SolidBox(new XVec3(0f, 0f, 700f - i), new XVec3(1f)));

            //One facet in each band of one wedge, the far ones first, each at its band's inner edge: a band's turn comes by
            //where the band begins
            SolidSurface surface = new();
            float[] radii = { 321f, 161f, 81f, 50f, 25f };
            foreach (float r in radii)
                surface.Facing(new XVec3(r, 0f, -1f), new XVec3(r + 2f, 0f, -1f), new XVec3(r, 0f, -3f), new XVec3(r, 5f, -2f));

            using Scenery scenery = new(new SceneSolids(null, float.PositiveInfinity, boxes, new[] { SolidCylinder.Upright(0f, 300f, 0f, 5f, 1f) },
                surface.Points), whole: false);
            Simulation simulation = scenery.World.Simulation;

            float Furthest(int from)
            {
                float furthest = 0f;
                for (int i = from; i < simulation.Statics.Count; i++)
                {
                    Vec3 at = simulation.Statics[simulation.Statics.IndexToHandle[i]].Pose.Position;
                    furthest = MathF.Max(furthest, MathF.Sqrt(at.X * at.X + at.Z * at.Z));
                }
                return furthest;
            }

            float Nearest(int from)
            {
                float nearest = float.MaxValue;
                for (int i = from; i < simulation.Statics.Count; i++)
                {
                    BoundingBox bounds = simulation.Statics[simulation.Statics.IndexToHandle[i]].BoundingBox;
                    float x = MathF.Max(bounds.Min.X, MathF.Min(0f, bounds.Max.X)), z = MathF.Max(bounds.Min.Z, MathF.Min(0f, bounds.Max.Z));
                    nearest = MathF.Min(nearest, MathF.Sqrt(x * x + z * z));
                }
                return nearest;
            }

            //With the world: the near boxes and the two facets inside the band
            Assert.True(scenery.Colliders.Pending);
            Assert.Equal(NEAR_BOXES + 2, simulation.Statics.Count);
            Assert.True(Furthest(0) < SceneColliders.BAND_RADIUS, "something past the band was built with the world");
            Assert.Equal(radii.Length, scenery.Colliders.Triangles);

            float last = 0f;
            int pieces = 0;
            while (scenery.Colliders.Pending)
            {
                int before = simulation.Statics.Count;
                scenery.Colliders.BuildMore();
                int added = simulation.Statics.Count - before;
                pieces++;

                Assert.InRange(added, 1, SceneColliders.PRIMITIVE_BATCH);

                //No nearer than the piece before it, give or take a box's own size
                float nearest = Nearest(before);
                Assert.True(nearest >= last - 2f, FormattableString.Invariant(
                    $"piece {pieces} reaches in to {nearest:0.0} after one that began at {last:0.0}"));
                last = nearest;
            }

            //Three far facets, the cylinder, and the far boxes in three batches
            Assert.Equal(3 + 1 + 3, pieces);
            Assert.Equal(NEAR_BOXES + FAR_BOXES + radii.Length + 1, simulation.Statics.Count);
            Assert.Equal(simulation.Statics.Count, scenery.Colliders.Statics);

            scenery.Colliders.BuildMore();
            Assert.Equal(NEAR_BOXES + FAR_BOXES + radii.Length + 1, simulation.Statics.Count);
        }

        /// <summary>
        /// A box, a cylinder or a triangle that cannot be a collider is left out and counted, and the rest of the scene
        /// is built: a size or a point that is not a number, a box with no thickness, a cylinder whose axis is no
        /// direction, a triangle with no area. A level starts on bad scene data, and the host's log says how much of it.
        /// </summary>
        [Fact]
        public void WhatCannotBeACollidersIsRefusedAndCounted()
        {
            SolidBox[] boxes =
            {
                new(new XVec3(50f, 0f, 0f), new XVec3(2f)),
                new(new XVec3(50f, 0f, 5f), new XVec3(2f, 0f, 2f)),
                new(new XVec3(float.NaN, 0f, 5f), new XVec3(2f)),
                new(new XVec3(50f, 0f, 9f), new XVec3(2f, float.PositiveInfinity, 2f)),
            };

            SolidCylinder[] cylinders =
            {
                SolidCylinder.Upright(60f, 0f, 0f, 4f, 1f),
                SolidCylinder.Upright(60f, 4f, 0f, 4f, 0f),
                SolidCylinder.Upright(60f, 8f, 2f, 2f, 1f),
                SolidCylinder.Upright(60f, float.NaN, 0f, 4f, 1f),
            };

            SolidSurface surface = new();
            surface.AsDrawn(new XVec3(70f, 0f, 0f), new XVec3(72f, 0f, 0f), new XVec3(70f, 0f, 2f));
            surface.AsDrawn(new XVec3(70f, 0f, 4f), new XVec3(72f, 0f, 4f), new XVec3(74f, 0f, 4f));
            surface.AsDrawn(new XVec3(70f, float.NaN, 6f), new XVec3(72f, 0f, 6f), new XVec3(70f, 0f, 8f));

            using Scenery scenery = new(new SceneSolids(null, float.PositiveInfinity, boxes, cylinders, surface.Points));

            Assert.Equal(3 + 3 + 2, scenery.Colliders.Refused);
            Assert.Equal(3, scenery.Colliders.Statics);
            Assert.Equal(1, scenery.Colliders.Triangles);

            //And the world steps with what was kept in it
            scenery.Loose(new Vec3(50f, 3f, 0f));
            scenery.Run(1f);
            Assert.Equal(1f + RADIUS, scenery.Balls[0].BallReference.Pose.Position.Y, 2);
        }

        /// <summary>An outline is something: not no ground with nothing on it, and not triangles in other than threes.
        /// And props added to a ground keep the ground (<see cref="SceneSolids.With"/>).</summary>
        [Fact]
        public void AnOutlineIsAGroundOrSomethingSolid()
        {
            Assert.Throws<ArgumentException>(() => new SceneSolids(null, float.PositiveInfinity, null, null, null));
            Assert.Throws<ArgumentException>(() => new SceneSolids(null, float.PositiveInfinity, null, null, new XVec3[4]));
            Assert.Throws<ArgumentNullException>(() => new SceneSolids(null));

            SceneSolids ground = new((_, _) => -13.5f);
            SceneSolids with = ground.With(new[] { new SolidBox(new XVec3(50f, 0f, 0f), XVec3.One) },
                new[] { SolidCylinder.Upright(60f, 0f, 0f, 4f, 1f) }, new XVec3[3]);

            Assert.Same(ground.Ground, with.Ground);
            Assert.Equal(ground.GroundReach, with.GroundReach);
            Assert.Equal(1, with.Boxes.Length);
            Assert.Equal(1, with.Cylinders.Length);
            Assert.Equal(3, with.Triangles.Length);
            Assert.Equal(0, ground.Boxes.Length);
        }

        /// <summary>
        /// A shot stopped under a roof is spent there (<see cref="SceneColliders.DecideStruck"/>): fired up from the
        /// gun's ring in a real level under the big top's canvas and under the cavern's vault, steeply and inside the
        /// radius the escape watch decides a shot at, every shot is a miss within the second it takes to reach the roof.
        /// The failing branch is built every run: left to the contact handler alone, a good share of the same shots are
        /// still undecided three seconds on (the ball is brought exactly into touch and gravity takes it away again).
        /// </summary>
        [Theory]
        [InlineData("circus")]
        [InlineData("cavern")]
        public void AShotStoppedUnderARoofIsSpentThere(string scene)
        {
            (int Missed, int Undecided, int Longest) Fire(bool decide)
            {
                using ShotRig rig = new("Pennant.json");
                SceneColliders colliders = SceneColliders.Build(rig.Hung.World.Simulation, rig.Hung.World.BufferPool, Solids(scene));
                colliders.BuildRest();
                rig.Hung.World.PerStepForces = dt => colliders.Hold(rig.Shots, dt);
                if (decide) rig.Scenery = colliders;

                int missed = 0, undecided = 0, longest = 0;
                for (int b = 0; b < 8; b++)
                    foreach (float up in new[] { 45f, 60f, 75f, 85f })
                        foreach (float outward in new[] { 0.2f, 0.6f, 1f })
                        {
                            float bearing = (b + 0.3f) / 8f * MathF.Tau, e = up * MathF.PI / 180f;
                            XVec3 radial = new(MathF.Cos(bearing), 0f, MathF.Sin(bearing));
                            XVec3 muzzle = radial * 18f + new XVec3(0f, -6.5f, 0f);
                            XVec3 aim = XVec3.Normalize(radial * (MathF.Cos(e) * outward) + new XVec3(0f, MathF.Sin(e), 0f));

                            ShotResult result = rig.Fire(muzzle, muzzle + aim * 20f, 0f, withoutGhost: true);
                            longest = Math.Max(longest, result.Steps);

                            if (result.Outcome == ShotOutcome.Missed) missed++;
                            else if (result.Outcome == ShotOutcome.Unresolved) undecided++;
                            else Assert.Fail($"a shot fired up and away from the cluster ended {result.Outcome}");
                        }

                return (missed, undecided, longest);
            }

            (int missed, int undecided, int longest) = Fire(decide: true);
            Assert.True(undecided == 0, $"{scene}: {undecided} shots stopped under the roof were never spent");
            Assert.True(longest <= 120, $"{scene}: the roof took {longest} steps to spend a shot");

            (_, int left, _) = Fire(decide: false);
            Assert.True(left > (missed + undecided) / 5, $"{scene}: only {left} shots were left undecided by the handler alone: the check above sees little");
        }
    }
}
