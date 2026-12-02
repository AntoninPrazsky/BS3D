using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.BS3D;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Xunit;
using Xunit.Abstractions;

namespace BS3D.Tests
{
    /// <summary>
    /// <b>The gun's wheel hides its own inside from the sky</b> (#1288). The plates' inner faces and the hub carry one figure
    /// of it (<see cref="OmniWheelMesh.ENCLOSURE_INSIDE"/>), the rollers a direction (<see cref="OmniWheelMesh.RollerSurroundings"/>)
    /// that <c>EnclosedVS</c> turns into a share, and both were fitted to a ray cast of the wheel. This repeats the cast
    /// against <see cref="CannonRig"/>'s own figures and the shader's own constants, so a wheel retuned without them is refused
    /// rather than drawn with the old one's shade.
    /// </summary>
    public class WheelEnclosureTests
    {
        private readonly ITestOutputHelper _output;

        public WheelEnclosureTests(ITestOutputHelper output) => _output = output;

        private static float Rig(string name) =>
            Convert.ToSingle(typeof(CannonRig).GetField(name, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public).GetValue(null));

        private static readonly float WheelRadius = Rig("WHEEL_RADIUS");
        private static readonly float RollerRadius = Rig("ROLLER_RADIUS");
        private static readonly float RollerHalfLength = Rig("ROLLER_HALF_LENGTH");
        private static readonly float RowOffset = Rig("ROLLER_ROW_OFFSET");
        private static readonly float HubRadius = Rig("HUB_RADIUS");
        private static readonly float PlateRadius = WheelRadius - RollerRadius;
        private static readonly float PlateInnerX = RowOffset + RollerRadius;
        private static readonly float PlateOuterX = PlateInnerX + Rig("PLATE_THICKNESS");

        private static readonly Matrix[] Seats = OmniWheelMesh.RollerSeats(WheelRadius, RollerRadius, RollerHalfLength, RowOffset,
            (int)Rig("ROLLER_ROWS"), (int)Rig("ROLLERS_PER_ROW"));

        //A roller as a string of spheres along its axis, at the envelope's radius less the flutes' mean depth
        private const int SPHERES = 11;
        private const float FLUTED = 0.92f;

        private static float RollerRadiusAt(float t) =>
            FLUTED * MathF.Max(WheelRadius - MathF.Sqrt(PlateRadius * PlateRadius + t * t), 0f);

        private static readonly (Vector3 Centre, float Radius, int Roller)[] Spheres = Seats.SelectMany((seat, roller) =>
            Enumerable.Range(0, SPHERES).Select(k =>
            {
                float t = MathHelper.Lerp(-RollerHalfLength, RollerHalfLength, k / (SPHERES - 1f));
                return (Vector3.Transform(new Vector3(t, 0f, 0f), seat), RollerRadiusAt(t), roller);
            })).ToArray();

        /// <summary>The share of a point's cosine-weighted hemisphere that leaves the wheel; <paramref name="self"/> is the
        /// roller the point is on.</summary>
        private static float Openness(Vector3 point, Vector3 normal, int self = -1)
        {
            const int RAYS = 1024;
            const float GOLDEN = 2.39996323f;

            Vector3 tangent = Vector3.Normalize(Vector3.Cross(normal, MathF.Abs(normal.X) < 0.9f ? Vector3.UnitX : Vector3.UnitY));
            Vector3 across = Vector3.Cross(normal, tangent);
            Vector3 from = point + normal * 2e-3f;
            int open = 0;

            for (int i = 0; i < RAYS; i++)
            {
                float u = (i + 0.5f) / RAYS, r = MathF.Sqrt(u), angle = i * GOLDEN;
                Vector3 ray = tangent * (r * MathF.Cos(angle)) + across * (r * MathF.Sin(angle)) + normal * MathF.Sqrt(1f - u);
                if (!Hits(from, ray, self)) open++;
            }

            return open / (float)RAYS;
        }

        private static bool Hits(Vector3 from, Vector3 ray, int self)
        {
            foreach ((Vector3 centre, float radius, int roller) in Spheres)
            {
                if (roller == self) continue;
                Vector3 off = from - centre;
                float b = Vector3.Dot(off, ray), under = b * b - off.LengthSquared() + radius * radius;
                if (under > 0f && -b - MathF.Sqrt(under) > 1e-3f) return true;
            }

            foreach (float x in new[] { -PlateOuterX, -PlateInnerX, PlateInnerX, PlateOuterX })
            {
                float at = (x - from.X) / ray.X;
                if (at > 1e-3f && Radial(from + ray * at) < PlateRadius) return true;
            }

            float a = ray.Y * ray.Y + ray.Z * ray.Z, half = from.Y * ray.Y + from.Z * ray.Z;
            float hub = half * half - a * (from.Y * from.Y + from.Z * from.Z - HubRadius * HubRadius);
            float reach = (-half - MathF.Sqrt(MathF.Max(hub, 0f))) / MathF.Max(a, 1e-9f);
            return hub > 0f && reach > 1e-3f && MathF.Abs(from.X + ray.X * reach) < PlateInnerX;
        }

        private static float Radial(Vector3 p) => MathF.Sqrt(p.Y * p.Y + p.Z * p.Z);

        [Fact]
        public void The_body_is_as_dark_inside_as_the_rollers_and_plates_make_it()
        {
            List<VertexPositionNormalTexture> vertices = OmniWheelMesh.Compose(WheelRadius, RollerRadius, RowOffset, HubRadius,
                Rig("PLATE_THICKNESS")).Geometry.Vertices;

            int inside = 0;

            foreach (VertexPositionNormalTexture v in vertices)
            {
                bool innerFace = MathF.Abs(MathF.Abs(v.Position.X) - PlateInnerX) < 1e-4f && v.Normal.X * v.Position.X < -1e-4f;
                bool onFace = MathF.Abs(v.Position.X) > PlateOuterX - 1e-4f && v.Normal.X * v.Position.X > 0.1f && Radial(v.Position) > HubRadius + 1e-3f;

                if (innerFace)
                {
                    inside++;
                    Assert.Equal(OmniWheelMesh.ENCLOSURE_INSIDE, v.TextureCoordinate.X);
                }

                //The hub face stands in the open and is drawn exactly as it was
                if (onFace) Assert.Equal(0f, v.TextureCoordinate.X);
            }

            Assert.True(inside > 0, "no vertex of a plate's inner face was found");

            //Over the whole of the inner face and the hub: one figure serves it all
            foreach (float angle in new[] { 0f, 0.13f, 0.26f, 0.39f, 0.52f, 0.65f })
            {
                Vector3 around = new(0f, MathF.Cos(angle), MathF.Sin(angle));

                foreach (float r in new[] { 0.2f, 0.4f, 0.6f, 0.8f, 0.9f, 0.97f })
                    Near(1f - OmniWheelMesh.ENCLOSURE_INSIDE,
                        Openness(Vector3.UnitX * PlateInnerX + around * (PlateRadius * r), -Vector3.UnitX), 0.08f, $"the inner face at {r:F2}");

                foreach (float x in new[] { 0f, 0.15f, 0.3f })
                    Near(1f - OmniWheelMesh.ENCLOSURE_INSIDE, Openness(Vector3.UnitX * x + around * HubRadius, around), 0.08f, $"the hub at {x:F2}");

                Near(1f - OmniWheelMesh.ENCLOSURE_RIM,
                    Openness(Vector3.UnitX * ((PlateInnerX + PlateOuterX) * 0.5f) + around * PlateRadius, around), 0.08f, "the plate's rim");
            }
        }

        [Fact]
        public void A_roller_is_dark_towards_its_surroundings_and_open_away_from_them()
        {
            float flank = Shader("ENCLOSED_FLANK"), slope = Shader("ENCLOSED_SLOPE"), floor = Shader("ENCLOSED_OPENNESS_FLOOR");
            Vector3[] surroundings = OmniWheelMesh.RollerSurroundings(Seats);
            Assert.Equal(Seats.Length, surroundings.Length);

            float worst = 0f, squared = 0f, plainSquared = 0f;
            int cases = 0;

            //One roller of each row: the others are these turned
            foreach (int roller in new[] { 0, Seats.Length / 2 })
            {
                Assert.Equal(1f, surroundings[roller].Length(), 3);

                foreach (float t in new[] { -0.25f, -0.12f, 0f, 0.12f, 0.25f })
                    for (int degrees = 0; degrees < 360; degrees += 15)
                    {
                        float angle = MathHelper.ToRadians(degrees);
                        Vector3 radial = new(0f, MathF.Cos(angle), MathF.Sin(angle));
                        Vector3 normal = Vector3.TransformNormal(radial, Seats[roller]);
                        Vector3 point = Vector3.Transform(new Vector3(t, 0f, 0f) + radial * RollerRadiusAt(t), Seats[roller]);

                        float cast = Openness(point, normal, roller);
                        float drawn = Math.Clamp(1f - flank - slope * Vector3.Dot(normal, surroundings[roller]), floor, 1f);

                        worst = MathF.Max(worst, MathF.Abs(cast - drawn));
                        squared += (cast - drawn) * (cast - drawn);
                        plainSquared += (cast - 1f) * (cast - 1f);
                        cases++;
                        Near(cast, drawn, 0.25f, $"roller {roller}, {degrees} degrees round it, {t:F2} along");
                    }
            }

            float miss = MathF.Sqrt(squared / cases), plainMiss = MathF.Sqrt(plainSquared / cases);
            _output.WriteLine($"the fit misses the cast by {miss:F3} (RMS), {worst:F3} at worst; fully lit, as it was drawn, by {plainMiss:F3}");
            Assert.True(miss < 0.08f, $"the fit misses the cast by {miss:F3}");

            //The plain material it replaced lit every side in full: the same measure refuses it
            Assert.True(plainMiss > 0.5f, $"a fully lit roller misses the cast by only {plainMiss:F3}");
        }

        private static void Near(float expected, float actual, float within, string where) =>
            Assert.True(MathF.Abs(expected - actual) <= within, $"{where}: {actual:F3} drawn or cast against {expected:F3}");

        private static float Shader(string name)
        {
            string source = File.ReadAllText(Path.Combine(RepoRoot(), "BS3DLibs", "Prazsky.Shaders", "Content", "Shaders", "InstancedModel", "Lighting.fxh"));
            Match match = Regex.Match(source, $@"^static const float {name} = ([\d.]+);", RegexOptions.Multiline);
            Assert.True(match.Success, $"Lighting.fxh defines no {name}");
            return float.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        private static string RepoRoot()
        {
            DirectoryInfo at = new(AppContext.BaseDirectory);
            while (at != null && !File.Exists(Path.Combine(at.FullName, "Game.sln"))) at = at.Parent;
            Assert.NotNull(at);
            return at.FullName;
        }
    }
}
