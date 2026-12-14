using BepuPhysics;
using BepuPhysics.Collidables;
using Microsoft.Xna.Framework;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using Prazsky.BS3D.Physics;
using Prazsky.Core.Tools;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The ceiling-anchor regression of #561. A ball landing in a free cell of the TOP level is tied to the
    /// glass as well as to its neighbours, and that anchor is the ball's world X/Z written into the plate's
    /// frame — so <see cref="BallsConstraintsBuilder.AttachBallToStructure"/> has to be handed the world offset
    /// the structure was built with. <see cref="Prazsky.BS3D.Levels.ClusterHang.FitWorldOffset"/> was −6.5 to
    /// −8.5 in X and Z across the shipped levels, and without it the new ball was anchored that far off its
    /// cell and settled several units from where its neighbours hold it. Since <c>BallsMap.Center</c> centres on
    /// the top level's midpoint the fit's own X/Z is at most a few cells, so the level is hung
    /// <see cref="LATERAL"/> further off the axis on purpose: the attach must honour whatever offset the
    /// structure was built with, and a small one would not tell a missing offset from a present one.
    /// </summary>
    public class TopLevelAttachTests
    {
        /// <summary>How long the attached ball is left hanging before it is measured.</summary>
        private const float SETTLE_SECONDS = 6f;

        /// <summary>How far off its lattice offset from its neighbour the ball may settle.</summary>
        private const float TOLERANCE = 0.1f;

        /// <summary>
        /// A shipped level whose top level has free cells beside occupied ones. Named rather than searched for,
        /// so the gate always measures the same thing; the test asserts the cell it needs is there.
        /// </summary>
        private const string LEVEL = "Anchor.json";

        /// <summary>The deliberate extra offset in X and Z, in world units.</summary>
        private static readonly Vector3 LATERAL = new(5f, 0f, -4f);

        [Fact]
        public void BallAttachedToTheTopLevelStaysInItsCell()
        {
            float error = AttachAndMeasure(useWorldOffset: true, out float worldOffsetXZ);

            Assert.True(worldOffsetXZ > 1f, $"the level's world offset is only {worldOffsetXZ:0.00} in X/Z, which would not tell a missing offset from a present one");
            Assert.True(error < TOLERANCE, $"the attached ball settled {error:0.000} off its lattice position relative to its neighbour");
        }

        /// <summary>
        /// Hangs <see cref="LEVEL"/>, lands one ball in a free top-level cell beside an occupied one exactly as
        /// SagProbe lands a shot (a body at the cell's world position, placed in the map and the array, then
        /// <see cref="BallsConstraintsBuilder.AttachBallToStructure"/>), runs the world for
        /// <see cref="SETTLE_SECONDS"/> and returns how far the pair's separation is from the lattice's.
        /// </summary>
        /// <param name="useWorldOffset">False passes a zero offset to the attach — the #561 defect — which is
        /// how the check was seen to fail (docs/formats-and-tools.md records the numbers).</param>
        internal static float AttachAndMeasure(bool useWorldOffset, out float worldOffsetXZ)
        {
            using HungLevel hung = HungLevel.FromLevelFile(Shipped.Level(LEVEL), LATERAL);

            worldOffsetXZ = new Vector2(hung.WorldOffset.X, hung.WorldOffset.Z).Length();

            Assert.True(TryFindFreeTopCell(hung.Map, out XZLevel cell, out XZLevel neighbour),
                $"{LEVEL} has no free top-level cell beside an occupied one any more; pick another level");

            //Let the untouched cluster settle first, as a level does before the first shot lands
            hung.Run(1f);

            Vector3 rest = hung.Map.GetRealCenteredPosition(cell) + hung.WorldOffset;
            PhysicsBall landed = Land(hung, cell, neighbour, rest, useWorldOffset, out _);

            hung.Run(SETTLE_SECONDS);

            System.Numerics.Vector3 actual = landed.BallReference.Pose.Position
                - hung.Balls[neighbour.X, neighbour.Z, neighbour.Level].BallReference.Pose.Position;
            Vector3 lattice = hung.Map.GetRealCenteredPosition(cell) - hung.Map.GetRealCenteredPosition(neighbour);

            return (actual.ToXna() - lattice).Length();
        }

        /// <summary>
        /// The glass socket's gap as the attach makes it (#1352): how far a top-level landing is put from its glass rest is
        /// how far the solver will haul it, and the group it joins, up to the plate. At its cell's rest the socket starts
        /// shut; put a unit low, as a landing beside a sagging ball is, it starts a unit open, and the attach says so.
        /// </summary>
        [Theory]
        [InlineData(0f)]
        [InlineData(1f)]
        [InlineData(2.5f)]
        public void A_top_level_landing_says_how_far_open_its_glass_socket_starts(float low)
        {
            using HungLevel hung = HungLevel.FromLevelFile(Shipped.Level(LEVEL), LATERAL);
            Assert.True(TryFindFreeTopCell(hung.Map, out XZLevel cell, out XZLevel neighbour));
            hung.Run(1f);

            //The glass rest, which is not the lattice's place: the plate's CLEARANCE holds the top level a unit over it
            Vector3 ideal = hung.Map.GetRealCenteredPosition(cell) + hung.WorldOffset;
            Vector3 at = new(ideal.X, BallsConstraintsBuilder.CeilingRestY(hung.Ceiling.Pose.Position.Y) - low, ideal.Z);
            Land(hung, cell, neighbour, at, useWorldOffset: true, out float? gap);

            Assert.True(gap.HasValue, "a top-level landing made no glass socket");
            Assert.InRange(gap.Value, low - 0.02f, low + 0.02f);
        }

        /// <summary>
        /// The haul refused (#1352, the owner's ruling of 2026-12-13): a touch whose struck ball drifts so far off the glass
        /// that a top-level landing would start its socket more than <see cref="ShotPlacement.MAX_GLASS_HAUL"/> open is offered
        /// no top-level cell, nor kept to a top-level ghost, while the same touch with the glass where it hangs is offered one.
        /// The plate is raised rather than the ball pulled down: the haul is the drift against the plate either way.
        /// </summary>
        [Fact]
        public void A_shot_is_not_offered_a_top_level_cell_the_glass_would_haul_it_up_to()
        {
            using HungLevel hung = HungLevel.FromLevelFile(Shipped.Level(LEVEL), LATERAL);
            Assert.True(TryFindFreeTopCell(hung.Map, out XZLevel cell, out XZLevel neighbour));
            hung.Run(1f);

            int top = hung.Map.Levels - 1;
            PhysicsBall hit = hung.Balls[neighbour.X, neighbour.Z, neighbour.Level];
            Vector3 towards = Vector3.Normalize(hung.Map.GetRealCenteredPosition(cell) - hung.Map.GetRealCenteredPosition(neighbour));
            Vector3 contact = hit.BallReference.Pose.Position.ToXna() + towards * BallsConstraintsBuilder.BALL_RADIUS;
            Vector3 glass = hung.Ceiling.Pose.Position.ToXna();

            Assert.True(ShotPlacement.TrySolveAgainstBall(hung.Map, hit, contact, hung.WorldOffset, glass, out XZLevel atRest,
                out Vector3 drift), "the touch beside a free top-level cell found no cell at all");
            Assert.Equal(cell, atRest);
            Assert.True(ShotPlacement.GlassHaul(hung.Map, cell, hung.WorldOffset, drift, glass) < 0.2f,
                "a top-level ball hanging at its glass rest already reads as a haul");

            Vector3 raised = glass + new Vector3(0f, 3f, 0f);
            Assert.True(ShotPlacement.RefusesTopLevel(hung.Map, hung.WorldOffset, drift, raised));

            bool landed = ShotPlacement.TrySolveAgainstBall(hung.Map, hit, contact, hung.WorldOffset, raised, out XZLevel elsewhere,
                out _);
            Assert.False(landed && elsewhere.Level == top, $"offered top-level cell ({elsewhere.X}, {elsewhere.Z}, {elsewhere.Level}) with the glass 3 units off");

            //And a ghost the shot left with is not kept to the top level once the glass would haul it there. The refusal has to
            //leave a lower cell for that question to be asked at all, so its absence fails rather than skipping the case
            Assert.True(landed, "the refused top-level touch found no lower cell, so the ghost case below would prove nothing");
            Assert.True(ShotPlacement.KeepsPromise(hung.Map, hit, contact, hung.WorldOffset, drift, glass, elsewhere, cell, hit),
                "the top-level ghost was not kept even with the glass where it hangs, so the case below proves nothing");
            Assert.False(ShotPlacement.KeepsPromise(hung.Map, hit, contact, hung.WorldOffset, drift, raised, elsewhere, cell, hit),
                "a top-level ghost was kept although the glass would haul the ball 3 units up");
        }

        /// <summary>
        /// The measure the solve refuses by is the attach's own (#1352): a ball put where a landing is put, for a struck ball
        /// hanging <paramref name="sag"/> under its place, makes exactly the glass socket <see cref="ShotPlacement.GlassHaul"/>
        /// predicted. A second formula would drift from the first, and the rule would refuse hauls that never happen.
        /// </summary>
        [Theory]
        [InlineData(0f)]
        [InlineData(1.5f)]
        public void The_haul_the_solve_refuses_by_is_the_gap_the_attach_makes(float sag)
        {
            using HungLevel hung = HungLevel.FromLevelFile(Shipped.Level(LEVEL), LATERAL);
            Assert.True(TryFindFreeTopCell(hung.Map, out XZLevel cell, out XZLevel neighbour));
            hung.Run(1f);

            Vector3 drift = hung.Balls[neighbour.X, neighbour.Z, neighbour.Level].BallReference.Pose.Position.ToXna()
                - (hung.Map.GetRealCenteredPosition(neighbour) + hung.WorldOffset) - new Vector3(0f, sag, 0f);
            float predicted = ShotPlacement.GlassHaul(hung.Map, cell, hung.WorldOffset, drift, hung.Ceiling.Pose.Position.ToXna());

            Land(hung, cell, neighbour, ShotPlacement.CellWorldPosition(hung.Map, cell, hung.WorldOffset, drift),
                useWorldOffset: true, out float? gap);

            Assert.True(gap.HasValue, "a top-level landing made no glass socket");
            Assert.InRange(gap.Value, predicted - 1e-3f, predicted + 1e-3f);
            Assert.InRange(predicted, sag - 0.2f, sag + 0.2f);
        }

        /// <summary>
        /// Lands one ball at <paramref name="at"/> in <paramref name="cell"/> exactly as SagProbe lands a shot (a body there,
        /// placed in the map and the array, then <see cref="BallsConstraintsBuilder.AttachBallToStructure"/>), with the type
        /// of <paramref name="neighbour"/>. <paramref name="glassGap"/> is what the attach returned.
        /// </summary>
        private static PhysicsBall Land(HungLevel hung, XZLevel cell, XZLevel neighbour, Vector3 at, bool useWorldOffset, out float? glassGap)
        {
            Vector3 rest = at;

            BodyHandle handle = hung.World.Simulation.Bodies.Add(BodyDescription.CreateDynamic(
                rest.ToNumerics(),
                new Sphere(BallsConstraintsBuilder.BALL_RADIUS).ComputeInertia(BallsConstraintsBuilder.BALL_MASS),
                new CollidableDescription(BallsConstraintsBuilder.GetSphereShapeIndex(hung.World.Simulation),
                    BallsConstraintsBuilder.SPECULATIVE_MARGIN),
                new BodyActivityDescription(PhysicsWorld.SLEEP_THRESHOLD)));

            BallType type = hung.Map.GetStaticBallsArray()[neighbour.X, neighbour.Z, neighbour.Level].Type;

            PhysicsBall landed = new()
            {
                BallReference = new BodyReference(handle, hung.World.Simulation.Bodies),
                Type = type,
                ArrayPosition = cell,
            };

            hung.Map.PutBallAt((byte)cell.X, (byte)cell.Z, (byte)cell.Level, type);
            hung.Balls[cell.X, cell.Z, cell.Level] = landed;

            glassGap = BallsConstraintsBuilder.AttachBallToStructure(landed, hung.Balls, hung.Map, hung.World.Simulation,
                hung.Ceiling, useWorldOffset ? hung.WorldOffset.ToNumerics() : System.Numerics.Vector3.Zero);

            return landed;
        }

        /// <summary>
        /// The first free top-level cell (by X, then Z) with an occupied same-level neighbour. Only a same-level
        /// neighbour is asked for: on the top level nothing is above, and one below is not required.
        /// </summary>
        private static bool TryFindFreeTopCell(BallsMap map, out XZLevel cell, out XZLevel neighbour)
        {
            StaticBall[,,] balls = map.GetStaticBallsArray();
            XZLevel size = map.GetStaticBallsArraySize();
            int top = size.Level - 1;

            for (int x = 0; x < size.X; x++)
                for (int z = 0; z < size.Z; z++)
                {
                    if (balls[x, z, top] != null) continue;

                    foreach (XZLevel n in BallsMap.GetNeighboringCells(new XZLevel(x, z, top), size))
                        if (n.Level == top && balls[n.X, n.Z, n.Level] != null)
                        {
                            cell = new XZLevel(x, z, top);
                            neighbour = n;
                            return true;
                        }
                }

            cell = neighbour = default;
            return false;
        }
    }
}
