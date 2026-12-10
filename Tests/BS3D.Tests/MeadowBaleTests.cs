using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The meadow's hay bales lie on the ground (#1338): the owner, 2026-12-08, "they often do not lie naturally on the
    /// meadow: they are partly in the air". A bale stood level at the height of the ground under its centre, so on a
    /// slope its downhill end hung in the air and its uphill end was buried.
    /// <para>
    /// The planting needs a device, so these roll sites of their own the way it rolls them (its band, its clearance of the
    /// path and the water, its slope limit) and lay each bale with the planting's own <see cref="MeadowScatter.BaleWorld"/>:
    /// many more sites than one seed plants, so every layout a seed can roll is among them. Measured against both surfaces
    /// a bale can be seen over, the exact field and what the grid draws between its vertices, on the desktop's ground and
    /// on the Potato path's.
    /// </para>
    /// </summary>
    public class MeadowBaleTests
    {
        private static readonly MeadowSceneConfig Config = new();

        //The ground a bale is held against (MeadowBenchTests' four): the exact field the planting stands on and the surface
        //the grid draws between its vertices, on the desktop and on the Potato path (64 cells of 15 over +-480, uncut)
        private static float Exact(float x, float z) => TerrainMirror.Meadow(x, z, Config);
        private static float DrawnOnDesktop(float x, float z) => TerrainMirror.OnGrid(
            (px, pz) => TerrainMirror.MeadowGround(px, pz, Config), MeadowBackdrop.MEADOW_GRID_N, MeadowBackdrop.MEADOW_EXTENT, x, z);
        private static float UncutField(float x, float z) => TerrainMirror.MeadowGround(x, z, Config);
        private static float DrawnOnPotato(float x, float z) => TerrainMirror.OnGrid(UncutField, 65, 960f, x, z);

        //How many sites are rolled: one seed plants 14 bales
        private const int ROLLS = 6000;

        /// <summary>
        /// Sites as the planting rolls them (<c>Site(110, 280)</c>), off the path, the brook and the pond by a bale's
        /// reach, with the scale and the yaw it rolls, and on ground a bale can lie on
        /// (<see cref="MeadowScatter.BaleCanLie"/>) unless <paramref name="anySlope"/>, which is the planting as it was.
        /// <b>One list for both paths</b>: where a bale may lie is asked of the field and takes no ground, so the desktop
        /// and the Potato path plant the same sites and only lay their bales along different ground.
        /// </summary>
        private static List<(float X, float Z, float Scale, float Yaw)> Sites(bool anySlope = false)
        {
            Random rng = new(1338);
            var sites = new List<(float, float, float, float)>();
            for (int i = 0; i < ROLLS; i++)
            {
                float a = (float)rng.NextDouble() * MathHelper.TwoPi;
                float d = MathF.Sqrt(MathHelper.Lerp(110f * 110f, 280f * 280f, (float)rng.NextDouble()));
                float x = MathF.Cos(a) * d, z = MathF.Sin(a) * d;
                float scale = 0.95f + 0.1f * (float)rng.NextDouble(), yaw = (float)rng.NextDouble() * MathHelper.TwoPi;

                if (!MeadowScatter.OffPathAndWater(Config, x, z, MeadowScatter.BALE_REACH)) continue;
                if (!anySlope && !MeadowScatter.BaleCanLie(Config, x, z)) continue;
                sites.Add((x, z, scale, yaw));
            }

            return sites;
        }

        /// <summary>
        /// How a bale lies over a surface, at the mesh's own underside: at nine stations along its length, the least
        /// height of the tube's lower half over the surface under it. <c>Air</c> is the most of those (a station with
        /// nothing of it down on the ground), <c>Buried</c> how far under the surface the deepest of them is.
        /// </summary>
        private static (float Air, float Buried) Lies(Matrix world, Func<float, float, float> surface)
        {
            const int STATIONS = 9, ROUND = 17;
            float air = float.MinValue, buried = float.MinValue;

            for (int s = 0; s < STATIONS; s++)
            {
                float along = MathHelper.Lerp(-MeadowScatter.BALE_HALF_LENGTH, MeadowScatter.BALE_HALF_LENGTH, s / (STATIONS - 1f));
                float least = float.MaxValue;
                for (int k = 0; k < ROUND; k++)
                {
                    float turn = MathHelper.ToRadians(MathHelper.Lerp(-80f, 80f, k / (ROUND - 1f)));
                    Vector3 at = Vector3.Transform(new Vector3(along, MeadowScatter.BALE_RADIUS * (1f - MathF.Cos(turn)),
                        MeadowScatter.BALE_RADIUS * MathF.Sin(turn)), world);
                    least = MathF.Min(least, at.Y - surface(at.X, at.Z));
                }

                air = MathF.Max(air, least);
                buried = MathF.Max(buried, -least);
            }

            return (air, buried);
        }

        //A bale as it was planted before #1338: level, at the height of the ground under its centre less the old sink
        private static Matrix AsItWas(Func<float, float, float> stand, float x, float z, float scale, float yaw) =>
            Matrix.CreateScale(scale) * Matrix.CreateRotationY(yaw) * Matrix.CreateTranslation(x, stand(x, z) - 0.24f, z);

        //What a bale lies on, as the planting has it (its own "rest"): the ground as drawn. On the desktop the grid's
        //surface and the field where it is lower (the swale and the crater are cut into the grid); on the Potato path the
        //grid alone
        private static float RestOnDesktop(float x, float z) => MeadowScatter.Rest(Exact, DrawnOnDesktop, cut: true, x, z);
        private static float RestOnPotato(float x, float z) => MeadowScatter.Rest(UncutField, DrawnOnPotato, cut: false, x, z);

        /// <summary>
        /// On the desktop's ground every bale lies along it: at every station of its length something of its underside is
        /// down in the ground, over the exact field and over the surface the grid draws alike, and nowhere is it sunk by
        /// more than 0.3 (its radius is 1.6; a bale settles <see cref="MeadowScatter.BALE_SINK"/> and a round thing
        /// stands a little into a slope across it). Seen to fail with the pitch turned the other way.
        /// </summary>
        [Fact]
        public void EveryBaleLiesAlongTheGroundUnderIt()
        {
            var sites = Sites();
            Assert.True(sites.Count > 2000, $"only {sites.Count} sites: the roll is not the planting's");

            foreach ((float x, float z, float scale, float yaw) in sites)
            {
                Matrix world = MeadowScatter.BaleWorld(RestOnDesktop, x, z, scale, yaw);
                (float airExact, float buriedExact) = Lies(world, Exact);
                (float airDrawn, float buriedDrawn) = Lies(world, DrawnOnDesktop);

                Assert.True(airExact <= 0f && airDrawn <= 0f, FormattableString.Invariant(
                    $"the bale at ({x:0.0}, {z:0.0}) has a part of its length {MathF.Max(airExact, airDrawn):0.000} in the air"));
                Assert.True(buriedExact <= 0.3f && buriedDrawn <= 0.3f, FormattableString.Invariant(
                    $"the bale at ({x:0.0}, {z:0.0}) is sunk {MathF.Max(buriedExact, buriedDrawn):0.000} into the ground"));
            }
        }

        /// <summary>
        /// And on the Potato path's, whose ground is its 15-unit grid and nothing else: over the surface that grid draws.
        /// (Three hundredths of air is a bale lying across the crease between two of the grid's triangles.) Seen to fail
        /// with the bales laid there on the lower of the field and the grid, as on the desktop: the field stands up to 0.6
        /// off the cells' planes, and a bale was sunk by as much.
        /// </summary>
        [Fact]
        public void EveryBaleLiesAlongThePotatoPathsGround()
        {
            var sites = Sites();
            Assert.True(sites.Count > 2000, $"only {sites.Count} sites: the roll is not the planting's");

            foreach ((float x, float z, float scale, float yaw) in sites)
            {
                (float air, float buried) = Lies(MeadowScatter.BaleWorld(RestOnPotato, x, z, scale, yaw), DrawnOnPotato);

                Assert.True(air <= 0.03f, FormattableString.Invariant($"the bale at ({x:0.0}, {z:0.0}) has a part of its length {air:0.000} in the air"));
                Assert.True(buried <= 0.3f, FormattableString.Invariant($"the bale at ({x:0.0}, {z:0.0}) is sunk {buried:0.000} into the ground"));
            }
        }

        /// <summary>
        /// The measure, on the planting as it was: a bale level at the height of the ground under its centre, anywhere the
        /// roll put it. More than a quarter of them had a part of their length in the air, the worst by over half a unit,
        /// and the worst was buried by more than a unit at its other end.
        /// </summary>
        [Fact]
        public void ABaleAsItWasPlantedHungInTheAirOnASlope()
        {
            var sites = Sites(anySlope: true);

            int floating = 0;
            float worst = 0f, deepest = 0f;
            foreach ((float x, float z, float scale, float yaw) in sites)
            {
                (float air, float buried) = Lies(AsItWas(Exact, x, z, scale, yaw), Exact);
                if (air > 0.02f) floating++;
                worst = MathF.Max(worst, air);
                deepest = MathF.Max(deepest, buried);
            }

            Assert.True(floating > sites.Count / 4 && worst > 0.5f && deepest > 1f, FormattableString.Invariant(
                $"{floating} of {sites.Count} bales in the air, the worst by {worst:0.00}, the deepest sunk {deepest:0.00}: the measure does not see the fault it was written for"));
        }

        //The way a bale's length points, and its pitch as rise over run
        private static (Vector2 Along, float Rise) Axis(Matrix world)
        {
            Vector3 axis = Vector3.Normalize(new Vector3(world.M11, world.M12, world.M13));
            Vector2 flat = new(axis.X, axis.Z);
            return (Vector2.Normalize(flat), axis.Y / flat.Length());
        }

        /// <summary>
        /// On level ground a bale keeps the way it was rolled and lies level. On a gentle slope it keeps its way and is
        /// pitched to the ground along its length. On a slope of <see cref="MeadowScatter.BALE_TURN_WHOLE"/> or more it
        /// lies down the fall line, whichever way it was rolled: across such a slope a round bale would roll. And past
        /// <see cref="MeadowScatter.BALE_SLOPE"/> the ground is none a bale is planted on.
        /// </summary>
        [Fact]
        public void ABaleIsPitchedToTheGroundAndTurnedDownASlope()
        {
            const float yaw = 0.9f;
            Vector2 rolled = new(MathF.Cos(yaw), -MathF.Sin(yaw));

            //The steepest site of the roll a bale lies on is at the limit, and the roll refuses some
            float steepest = 0f;
            foreach ((float x, float z, _, _) in Sites()) steepest = MathF.Max(steepest, MeadowScatter.BaleSlope(Exact, x, z).Length());
            Assert.InRange(steepest, MeadowScatter.BALE_SLOPE * 0.98f, MeadowScatter.BALE_SLOPE);
            Assert.True(Sites().Count < Sites(anySlope: true).Count * 3 / 4, "the slope limit refuses next to nothing");

            (Vector2 level, float levelRise) = Axis(MeadowScatter.BaleWorld((x, z) => -12f, 150f, 40f, 1f, yaw));
            Assert.True(MathF.Abs(Vector2.Dot(level, rolled)) > 0.9999f && MathF.Abs(levelRise) < 1e-4f, "a bale on level ground was turned or pitched");

            //Rising 0.05 a unit towards +x
            const float gentle = 0.05f;
            (Vector2 kept, float keptRise) = Axis(MeadowScatter.BaleWorld((x, z) => gentle * x, 150f, 40f, 1f, yaw));
            Assert.True(MathF.Abs(Vector2.Dot(kept, rolled)) > 0.9999f, "a bale on a gentle slope was turned");
            Assert.Equal(gentle * kept.X, keptRise, 3);

            foreach (float steep in new[] { MeadowScatter.BALE_TURN_WHOLE, MeadowScatter.BALE_SLOPE })
                foreach (float way in new[] { 0.9f, 2.4f, 4.1f, 5.7f })
                {
                    //Rising towards +z this time
                    Matrix world = MeadowScatter.BaleWorld((x, z) => steep * z, 150f, 40f, 1.03f, way);
                    (Vector2 along, float rise) = Axis(world);

                    Assert.True(MathF.Abs(along.Y) > 0.9999f, FormattableString.Invariant(
                        $"a bale rolled to {way} on a slope of {steep} lies ({along.X:0.00}, {along.Y:0.00}) and not down the fall line"));
                    Assert.Equal(steep * along.Y, rise, 3);

                    (float air, float buried) = Lies(world, (x, z) => steep * z);
                    Assert.True(air <= 0f && buried <= MeadowScatter.BALE_SINK + 0.01f, FormattableString.Invariant(
                        $"on a plane sloping {steep} a bale has {air:0.000} of air and is sunk {buried:0.000}"));

                    //And on ground rising across both axes, either way round: up and down a slope towards +z alone the two
                    //senses of the turn are one line, and a turn of the wrong sense passed
                    foreach (float across in new[] { 0.7f, -1.3f })
                    {
                        Vector2 fall = Vector2.Normalize(new Vector2(across, 1f));
                        (Vector2 lies, _) = Axis(MeadowScatter.BaleWorld((x, z) => steep * (fall.X * x + fall.Y * z), 150f, 40f, 1.03f, way));
                        Assert.True(MathF.Abs(Vector2.Dot(lies, fall)) > 0.9999f, FormattableString.Invariant(
                            $"a bale rolled to {way} on a slope of {steep} falling along ({fall.X:0.00}, {fall.Y:0.00}) lies ({lies.X:0.00}, {lies.Y:0.00})"));
                    }
                }
        }
    }
}
