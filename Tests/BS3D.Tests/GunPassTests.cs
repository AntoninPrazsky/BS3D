using BS3D.Screens;
using Microsoft.Xna.Framework;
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
using System.IO;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The front end's pass at the gun (#1040): the rules <see cref="GunPass"/> keeps by construction, held where a reader's
    /// care could not hold them. The lens stands a stand-off from the gun on its outer side through the whole sweep, never in
    /// the cluster's sphere and never past the scene's open ground, and on every shipped level it is already outside the
    /// sphere before the push-out has to move it. And the wide turn round the gun (#1398): it opens with the gun whole and the
    /// map's face to the lens, and lowers its aim to keep the gun whole on the near rim.
    /// </summary>
    public class GunPassTests
    {
        private static readonly Vector3 Gun = new(0f, -6.7f, 17.5f);

        [Fact]
        public void TheMiddleOfTheSweepIsStraightBehindTheGun()
        {
            GunPass.Pose(Gun, 8f, 3f, 1f, 0.5f, out Vector3 lens, out Vector3 aim);

            Assert.Equal(Gun.X, lens.X, 3);
            Assert.Equal(Gun.Z + 8f, lens.Z, 3);
            Assert.Equal(Gun.Y + 3f, lens.Y, 3);
            Assert.Equal(Gun.Y + GunPass.TARGET_LIFT, aim.Y, 3);
            Assert.Equal(Gun.Z, aim.Z, 3);
        }

        [Fact]
        public void TheSweepRunsFromOneFlankToTheOtherWhateverItsDirection()
        {
            GunPass.Pose(Gun, 8f, 3f, 1f, 0f, out Vector3 start, out _);
            GunPass.Pose(Gun, 8f, 3f, 1f, 1f, out Vector3 end, out _);
            GunPass.Pose(Gun, 8f, 3f, -1f, 0f, out Vector3 startBack, out _);

            //Level with the gun on one flank, then the other: a half turn about it, its width the stand-off either side
            Assert.Equal(Gun.Z, start.Z, 2);
            Assert.Equal(Gun.Z, end.Z, 2);
            Assert.Equal(8f, MathF.Abs(start.X - Gun.X), 2);
            Assert.Equal(-(start.X - Gun.X), end.X - Gun.X, 2);

            //The other direction starts where this one ends
            Assert.Equal(end.X, startBack.X, 2);
        }

        [Theory]
        [InlineData(0f, 17.5f, 5f)]
        [InlineData(17.5f, 0f, -6f)]
        [InlineData(-12f, -12f, 7f)]
        public void TheLensStaysOnTheGunsOuterSideThroughTheSweep(float x, float z, float y)
        {
            Vector3 gun = new(x, y, z);
            float gunReach = MathF.Sqrt(x * x + z * z);

            foreach (float direction in new[] { -1f, 1f })
                for (int step = 0; step <= 40; step++)
                {
                    GunPass.Pose(gun, 9f, 4f, direction, step / 40f, out Vector3 lens, out _);

                    //No nearer the axis than the gun is, so the sweep never goes in under the cluster's footprint
                    Assert.True(MathF.Sqrt(lens.X * lens.X + lens.Z * lens.Z) >= gunReach - 1e-3f,
                        $"direction {direction}, step {step}: the lens is nearer the axis than the gun");
                }
        }

        [Theory]
        [InlineData(1f)]
        [InlineData(-1f)]
        [InlineData(0.3f)]
        public void TheSweepStartsOnTheSideTheLensIsAlreadyOn(float side)
        {
            //A wide lens off to one side of the gun's outward line
            Vector3 tangent = new(-1f, 0f, 0f);
            Vector3 lens = new Vector3(0f, 0f, 40f) + tangent * 25f * MathF.Sign(side);

            float direction = GunPass.DirectionFrom(Gun, lens);
            GunPass.Pose(Gun, 9f, 4f, direction, 0f, out Vector3 start, out _);

            Assert.True(Vector3.Dot(start - Gun, tangent) * Vector3.Dot(lens - Gun, tangent) > 0f,
                "the pass starts on the far side of the gun from the lens, so the approach would cross it");
        }

        [Fact]
        public void KeepClearLeavesALensOutsideAloneAndPutsOneInsideOnTheSurface()
        {
            Vector3 centre = new(0f, 3f, 0f);

            Vector3 outside = new(20f, 3f, 0f);
            Assert.Equal(outside, GunPass.KeepClear(outside, centre, 15f));

            Vector3 inside = new(4f, 6f, -2f);
            Vector3 pushed = GunPass.KeepClear(inside, centre, 15f);

            Assert.Equal(15f, Vector3.Distance(pushed, centre), 3);

            //Straight out along the way it was already off the centre
            Assert.Equal(0f, Vector3.Cross(Vector3.Normalize(inside - centre), Vector3.Normalize(pushed - centre)).Length(), 4);

            //At the centre it still goes somewhere: out, and clear
            Assert.Equal(15f, Vector3.Distance(GunPass.KeepClear(centre, centre, 15f), centre), 3);
        }

        [Fact]
        public void KeepClearIsContinuous()
        {
            //A lens that grazes the sphere slides round it: a step of a hundredth of a unit moves the result by little more than that.
            //The path dips 2 units into the sphere and no nearer its middle; a path through the middle would flip the push-out from
            //one side to the other, which no lens that is held on the gun's outer side comes near
            Vector3 centre = Vector3.Zero;
            Vector3 previous = GunPass.KeepClear(new Vector3(-20f, 4f, 10f), centre, 12f);

            for (int i = 1; i <= 4000; i++)
            {
                Vector3 now = GunPass.KeepClear(new Vector3(-20f + i * 0.01f, 4f, 10f), centre, 12f);

                Assert.True(Vector3.Distance(previous, now) <= 0.03f, $"a jump of {Vector3.Distance(previous, now)} at step {i}");
                previous = now;
            }
        }

        [Fact]
        public void KeepInsideBringsALensInToTheOpenGroundAndLeavesItsHeight()
        {
            Vector3 lens = new(30f, -2f, 40f);

            Vector3 held = GunPass.KeepInside(lens, 35.2f);

            Assert.Equal(35.2f, MathF.Sqrt(held.X * held.X + held.Z * held.Z), 3);
            Assert.Equal(lens.Y, held.Y);

            //A scene with no clearing (infinity), or a nonsense one, leaves the lens where it is
            Assert.Equal(lens, GunPass.KeepInside(lens, float.PositiveInfinity));
            Assert.Equal(lens, GunPass.KeepInside(lens, 0f));
            Assert.Equal(lens, GunPass.KeepInside(lens, 80f));
        }

        /// <summary>
        /// The sweep is on the gun's outer side, and the gun is held outside the footprint by <see cref="GameCameraFit"/>, so on a
        /// shipped map the lens should be outside the cluster's bounding sphere with the pass's air to spare <b>without</b> the
        /// push-out. The push-out is the guarantee for a map the shipped set does not have; if it were doing the work on the set
        /// the pass would not be the circle round the gun it is meant to be. The framing is <c>BackdropScreen.SolveFraming</c>'s
        /// (the same four lines over the same helpers) and the gun is the session's fit at the widest and narrowest windows.
        /// </summary>
        [Theory]
        [InlineData(1.7778f)]
        [InlineData(2.4f)]
        [InlineData(1.25f)]
        public void ShippedLevelsNeedNoPushOutAroundTheGun(float aspect)
        {
            //The barrel's reach is the rig's own (a graphics device builds it); the figure is its measured one (3.40, the [menu] gun placed line) rounded up
            const float barrelReach = 4f;
            const float air = 3.5f;

            //What the pass rolls: the narrowest and widest stand-off, the lowest and highest lift
            float[] standOffs = { 7.5f, 12f };
            float[] lifts = { 3f, 5f };

            List<string> failures = new();
            float tightest = float.MaxValue;

            foreach (string file in Shipped.LevelFiles())
            {
                BallsMap map = new(Level.Load(file).Map);
                map.Center();

                Vector3 offset = ClusterHang.FitWorldOffset(map, out float fieldTopY);
                float ceilingCentreY = CeilingPlate.CentreYAbove(fieldTopY);
                float topLevelY = BallsConstraintsBuilder.CeilingRestY(ceilingCentreY);

                //The cluster's bounding sphere, off BackdropScreen.SolveFraming
                XZLevel size = map.GetStaticBallsArraySize();
                byte topLevel = (byte)(size.Level - 1);
                float topY = topLevelY + BallRenderSet.BALL_RADIUS;
                float bottomY = topLevelY - (topLevel - map.GetLowestOccupiedLevel()) / Constants.SQRT_TWO - BallRenderSet.BALL_RADIUS;
                float centreY = (topY + bottomY) * Constants.HALF;
                float halfX = CeilingPlate.FootprintFor(map.StageSizeX) * Constants.HALF;
                float halfZ = CeilingPlate.FootprintFor(map.StageSizeZ) * Constants.HALF;
                float halfHeight = (topY - bottomY) * Constants.HALF;
                float span = MathF.Sqrt(halfX * halfX + halfZ * halfZ + halfHeight * halfHeight);

                //The gun as a session fits it for this field
                Cannon cannon = new(new Vector3(0f, 5f, 0f), 20f);
                float framedTop = MathF.Min(CeilingPlate.TopFaceY(ceilingCentreY), offset.Y + 17f / Constants.SQRT_TWO);
                CameraFit fit = GameCameraFit.Solve(cannon, barrelReach, halfX, halfZ, offset.Y, framedTop, MathF.PI / 4.2f, aspect);
                cannon.OrbitRadius = fit.CannonOrbitRadius;

                Vector3 centre = new(0f, centreY, 0f);

                foreach (float standOff in standOffs)
                    foreach (float lift in lifts)
                        foreach (float direction in new[] { -1f, 1f })
                            for (int step = 0; step <= 40; step++)
                            {
                                GunPass.Pose(cannon.Position, standOff, lift, direction, step / 40f, out Vector3 lens, out _);

                                float margin = Vector3.Distance(lens, centre) - (span + air);
                                tightest = MathF.Min(tightest, margin);

                                if (margin < 0f) failures.Add($"{Path.GetFileName(file)} at {aspect}: stand-off {standOff}, lift {lift}, step {step}: {margin:F2} inside");
                            }
            }

            Assert.True(failures.Count == 0,
                $"{failures.Count} lenses needed the push-out (tightest margin {tightest:F2}); first: {(failures.Count > 0 ? failures[0] : "")}");
        }

        /// <summary>
        /// Where a gun is made is where a level starts it (<see cref="Cannon.Restart"/>), whatever a walk left, which is what the
        /// menu's gun relies on to stand where play stands it (#1398); and a lens with no gun to open for opens for that one.
        /// </summary>
        [Fact]
        public void TheMenusGunStandsWhereALevelStartsItsGun()
        {
            Cannon made = new(new Vector3(0f, 5f, 0f), 20f);
            Cannon played = new(new Vector3(0f, 5f, 0f), 20f);
            played.OrbitToFace(new Vector3(-20f, 0f, 3f));
            Assert.True(Vector3.Distance(made.Position, played.Position) > 10f);
            played.Restart();

            Assert.Equal(0f, Vector3.Distance(made.Position, played.Position), 3);
            Assert.Equal(0f, made.Position.X, 3);
            Assert.True(made.Position.Z > 0f);
            Assert.Equal(GunPass.OpeningBearing(made.Position), GunPass.OpeningBearing(Vector3.Zero), 5);
        }

        /// <summary>
        /// The first seconds of the menu (#1398), over every shipped level: for the shortest wide leg (WIDE_SECONDS, 12) from the
        /// opening bearing the gun is in the frame whole, with no help from the aim, and for the first six the lens is at least
        /// 40 degrees round from the edge of a flat level.
        /// </summary>
        [Theory]
        [InlineData(1.7778f)]
        [InlineData(2.4f)]
        public void TheWideTurnOpensWithTheGunWholeAndTheMapsFaceToTheLens(float aspect)
        {
            foreach (string file in Shipped.LevelFiles())
            {
                GlassPassTests.Framing f = GlassPassTests.FramingFor(file);
                Vector3 gun = GlassPassTests.GunFor(file, aspect);

                for (float t = 0f; t <= 12f; t += 0.5f)
                {
                    float angle = GunPass.OpeningBearing(gun) + GlassPassTests.WideRate * t;
                    GlassPassTests.WidePose(f, aspect, gun, angle, out Vector3 lens, out _);
                    (float foot, float side) = CarriageInFrame(lens, new Vector3(0f, f.CentreY, 0f), gun, aspect);

                    Assert.True(foot < 1f && side < 1f, $"{Path.GetFileName(file)} at {aspect}, {t} s: foot {foot:F2}, side {side:F2}");

                    //The flat levels lie across Z: from +X or -X they are an edge
                    if (t <= 6f) Assert.True(MathF.Abs(MathF.Sin(angle)) >= MathF.Sin(MathHelper.ToRadians(40f)), $"{t} s: the lens is at the sheet's edge");
                }
            }
        }

        /// <summary>
        /// All the way round (#1398): the gun is whole at every bearing of the wide turn, or the aim has gone as low as what hangs
        /// lets it, whose top then stands just inside the frame (the deepest maps, under a third of the set); the aim is only ever lowered, not at all with the gun on the far
        /// side, and it moves gently. The same turn without the drop cuts the gun on every shipped level, which is what says the
        /// check can fail.
        /// </summary>
        [Theory]
        [InlineData(1.7778f)]
        [InlineData(2.4f)]
        [InlineData(1.25f)]
        public void TheWideTurnKeepsTheGunWholeOnTheNearRim(float aspect)
        {
            const float step = MathHelper.TwoPi / 360f;
            List<string> failures = new();
            int cutWithout = 0, cutStill = 0, levels = 0;

            foreach (string file in Shipped.LevelFiles())
            {
                GlassPassTests.Framing f = GlassPassTests.FramingFor(file);
                Vector3 gun = GlassPassTests.GunFor(file, aspect);
                float previous = 0f, worstWithout = 0f;
                bool cut = false;

                for (int i = 0; i <= 360; i++)
                {
                    float round = MathHelper.Pi + i * step;   //from opposite the gun, all the way back there
                    float angle = MathF.Atan2(gun.Z, gun.X) + round;
                    GlassPassTests.WidePose(f, aspect, gun, angle, out Vector3 lens, out Vector3 target);

                    string at = $"{Path.GetFileName(file)} at {aspect}, {i - 180} deg round from the gun";
                    float drop = f.CentreY - target.Y;
                    Vector3 near = Vector3.Normalize(new Vector3(lens.X, 0f, lens.Z)) * f.SpanXZ * Constants.HALF + Vector3.Up * f.PlateTopY;
                    float top = InFrame(lens, target, near, aspect).Y;
                    (float foot, _) = CarriageInFrame(lens, target, gun, aspect);

                    worstWithout = MathF.Max(worstWithout, CarriageInFrame(lens, new Vector3(0f, f.CentreY, 0f), gun, aspect).Foot);

                    cut |= foot > 1f;
                    if (foot > 1f && top < 0.93f) failures.Add($"{at}: the foot at {foot:F2} with the top at {top:F2}");
                    if (top > 0.95f) failures.Add($"{at}: the top at {top:F2}");
                    if (drop < -1e-3f) failures.Add($"{at}: the aim raised by {-drop:F3}");
                    if (MathF.Cos(round) < -0.7f && drop > 0.02f) failures.Add($"{at}: the aim lowered by {drop:F2} with the gun on the far side");

                    //A degree of the turn is a quarter of a second: half a degree of pitch in it is two a second
                    float pitch = MathF.Atan2(target.Y - lens.Y, MathF.Sqrt(lens.X * lens.X + lens.Z * lens.Z));
                    if (i > 0 && MathF.Abs(pitch - previous) > MathHelper.ToRadians(0.6f))
                        failures.Add($"{at}: {MathHelper.ToDegrees(MathF.Abs(pitch - previous)):F2} deg of pitch in one of the turn");
                    previous = pitch;
                }

                levels++;
                if (worstWithout > 1f) cutWithout++;
                if (cut) cutStill++;
            }

            Assert.True(failures.Count == 0, $"{failures.Count} failures; first: {(failures.Count > 0 ? failures[0] : "")}");
            if (aspect > 1.5f) Assert.Equal(levels, cutWithout);
            Assert.True(cutStill * 3 < levels, $"the gun is still cut under {cutStill} of {levels} levels");
        }

        //Where a point stands in the frame, -1 to 1 either way
        private static Vector2 InFrame(Vector3 lens, Vector3 target, Vector3 point, float aspect)
        {
            Matrix frame = Matrix.CreateLookAt(lens, target, Vector3.Up)
                * Matrix.CreatePerspectiveFieldOfView(GlassPassTests.Fov, aspect, 0.1f, 1000f);
            Vector4 at = Vector4.Transform(new Vector4(point, 1f), frame);

            return new Vector2(at.X / at.W, at.Y / at.W);
        }

        //How far down the frame the carriage's lowest corner reaches and how far aside its widest: the wheels round the trunnions
        //and the trail's two feet behind them, on the stone, which is where a crop at the foot cut it (#1398)
        private static (float Foot, float Side) CarriageInFrame(Vector3 lens, Vector3 target, Vector3 gun, float aspect)
        {
            Vector3 outward = Vector3.Normalize(new Vector3(gun.X, 0f, gun.Z)), tangent = new(-outward.Z, 0f, outward.X);
            Vector3 stone = gun - Vector3.Up * CannonRig.StandHeight;
            float foot = float.MinValue, side = 0f;

            void Take(Vector3 point)
            {
                Vector2 at = InFrame(lens, target, point, aspect);
                foot = MathF.Max(foot, -at.Y);
                side = MathF.Max(side, MathF.Abs(at.X));
            }

            Take(stone + outward * CannonRig.TrailReach + tangent * CannonRig.TrailSpread);
            Take(stone + outward * CannonRig.TrailReach - tangent * CannonRig.TrailSpread);
            for (int i = 0; i < 8; i++)
                Take(stone + (outward * MathF.Cos(i * MathHelper.PiOver4) + tangent * MathF.Sin(i * MathHelper.PiOver4)) * CannonRig.StandReach);

            return (foot, side);
        }
    }
}
