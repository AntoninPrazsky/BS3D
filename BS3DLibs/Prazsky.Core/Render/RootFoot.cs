using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The foot of a trunk that has grown into its ground (#1224), as lists with no device: a skin round the trunk that swells into
    /// buttresses towards the ground, and out of every buttress a root that wanders over the ground, forks and dives into it. The
    /// references for the issue draw every spruce, beech and stump so, and the forest's trunks ended in a flat cut instead.
    /// <para>
    /// <b>It goes over a trunk that is already there</b> rather than being one: the skin's top ring stands inside the trunk
    /// (<see cref="TOP_INSIDE"/>) and the next one a hair over it, so whatever the trunk is built by, the bark of the same material
    /// runs on over the join. Y is 0 at the ground. The trunk may go on being leaned; the ground may be sloped: a foot is placed
    /// by a matrix whose X and Z run along the slope and whose Y along the trunk (<see cref="Stand"/>), so the roots lie on a
    /// hillside as they do on the flat.
    /// </para>
    /// <para>
    /// Every piece is closed from its own rings (<see cref="TubeGeometry.AddFan"/>), the skin's two ends inside the trunk and under
    /// the ground.
    /// </para>
    /// </summary>
    internal static class RootFoot
    {
        /// <summary>How a kind of tree stands: how many buttresses, how high up the trunk they leave it, how far past the bark they
        /// swell at the ground, how far from the axis the roots run (all in trunk radii), and how thick a root is where it leaves.</summary>
        public readonly record struct Form(int Buttresses, float Rise, float Swell, float Reach, float Root);

        /// <summary>A spruce: roots in every direction, close under the needles and a long way out, as a shallow-rooted tree's are.</summary>
        public static readonly Form SPRUCE = new(6, 2.3f, 0.8f, 6.4f, 0.42f);

        /// <summary>A beech: fewer, thicker, and gone into the ground sooner.</summary>
        public static readonly Form BROADLEAF = new(6, 2.8f, 0.85f, 6f, 0.42f);

        /// <summary>A stump: what a spruce leaves, the roots bared by the years.</summary>
        public static readonly Form STUMP = new(6, 1.6f, 0.65f, 5.6f, 0.36f);

        /// <summary>Where the skin's top ring stands, as a share of the trunk's radius there.</summary>
        public const float TOP_INSIDE = 0.9f;

        /// <summary>How deep under the ground the skin goes, in trunk radii.</summary>
        public const float DEPTH = 0.5f;

        /// <summary>
        /// How finely a foot is laid out: the rings up the skin, as shares of the buttresses' rise (close at the ground, where the swell is
        /// steep), the sides from one buttress to the next, a root's sides and stations, and from which of them it forks (0 is never).
        /// </summary>
        public sealed record Detail(float[] Rings, int GapSides, int RootSides, int Stations, int ForkAt);

        /// <summary>A foot a lens may come near: about 1 600 triangles. And one that stands further off than that, the same buttresses and
        /// the same roots, none of them forked, in a third of them.</summary>
        public static readonly Detail NEAR = new(new[] { 0f, 0.07f, 0.16f, 0.28f, 0.44f, 0.68f, 1f }, 5, 7, 11, 5),
            FAR = new(new[] { 0f, 0.14f, 0.4f, 1f }, 3, 4, 7, 0);

        //How wide a buttress is, as a share of the way to the next, and how fast it falls away up the trunk
        private const float RIDGE_WIDTH = 0.33f, FALL = 2.4f;

        private const int FORK_SIDES = 6;

        //How far a root turns from one station to the next, in radians, and how far it humps, in its own girth
        private const float WANDER = 0.42f, HUMP = 0.28f;

        /// <summary>The share of a buttress's swell left at <paramref name="share"/> of its rise; a little more under the ground.</summary>
        private static float Swell(float share) => share <= 0f ? 1f - 0.5f * share : MathF.Pow(1f - MathF.Min(share, 1f), FALL);

        /// <param name="trunk">The trunk's own radius at a height over the ground.</param>
        /// <param name="radius">The trunk's radius at breast height: what <paramref name="form"/> is in.</param>
        /// <param name="form">How this kind stands.</param>
        /// <param name="seed">Rolls where the buttresses stand, how strong each is and where its root goes.</param>
        /// <param name="detail"><see cref="NEAR"/> or <see cref="FAR"/>.</param>
        public static (List<VertexPositionNormalTexture> Vertices, List<short> Indices, BoundingSphere Bounds) Build(
            Func<float, float> trunk, float radius, Form form, int seed, Detail detail)
        {
            var rng = new Random(seed);
            var v = new List<VertexPositionNormalTexture>();
            var idx = new List<short>();
            float Roll(float from, float span) => from + span * (float)rng.NextDouble();

            int n = form.Buttresses, gap = detail.GapSides, sides = n * gap, stations = detail.Stations;
            var bearing = new float[n + 1];
            var strength = new float[n + 1];
            float turn = Roll(0f, MathHelper.TwoPi);
            for (int k = 0; k < n; k++)
            {
                bearing[k] = turn + MathHelper.TwoPi * (k + Roll(-0.2f, 0.4f)) / n;
                strength[k] = Roll(0.62f, 0.7f);
            }
            bearing[n] = bearing[0] + MathHelper.TwoPi;
            strength[n] = strength[0];

            //--- The skin
            float rise = form.Rise * radius;
            int rings = detail.Rings.Length + 1;
            var at = new Vector3[rings, sides + 1];
            for (int r = 0; r < rings; r++)
            {
                float share = r == 0 ? -DEPTH / form.Rise : detail.Rings[r - 1];
                float y = share * rise;
                float bark = trunk(MathF.Max(y, 0f)) * (r == rings - 1 ? TOP_INSIDE : 1.015f);
                for (int s = 0; s <= sides; s++)
                {
                    int k = Math.Min(s / gap, n - 1);
                    float f = s / (float)gap - k;
                    float a = MathHelper.Lerp(bearing[k], bearing[k + 1], f);
                    float ridge = strength[k] * MathF.Exp(-f * f / (RIDGE_WIDTH * RIDGE_WIDTH))
                        + strength[k + 1] * MathF.Exp(-(1f - f) * (1f - f) / (RIDGE_WIDTH * RIDGE_WIDTH));
                    //The hollows swell a little too, or the trunk stands between its buttresses as a pole does
                    float reach = bark + radius * form.Swell * (0.05f + 0.95f * ridge) * Swell(share);
                    at[r, s] = new Vector3(MathF.Sin(a) * reach, y, MathF.Cos(a) * reach);
                }
            }
            short first = (short)v.Count;
            for (int r = 0; r < rings; r++)
                for (int s = 0; s <= sides; s++)
                {
                    Vector3 round = at[r, s == sides ? 1 : s + 1] - at[r, s == 0 ? sides - 1 : s - 1];
                    Vector3 up = at[Math.Min(r + 1, rings - 1), s] - at[Math.Max(r - 1, 0), s];
                    v.Add(new VertexPositionNormalTexture(at[r, s], Vector3.Normalize(Vector3.Cross(round, up)), new Vector2(s / (float)sides, r / (rings - 1f))));
                }
            for (int r = 0; r + 1 < rings; r++)
            {
                int ring = first + r * (sides + 1), next = ring + sides + 1;
                for (int s = 0; s < sides; s++)
                {
                    idx.Add((short)(ring + s)); idx.Add((short)(next + s)); idx.Add((short)(ring + s + 1));
                    idx.Add((short)(ring + s + 1)); idx.Add((short)(next + s)); idx.Add((short)(next + s + 1));
                }
            }
            TubeGeometry.AddFan(v, idx, first, sides, new Vector3(0f, -DEPTH * radius, 0f), Vector3.Down, reversed: true);
            TubeGeometry.AddFan(v, idx, (short)(first + (rings - 1) * (sides + 1)), sides, new Vector3(0f, rise, 0f), Vector3.Up, reversed: false);

            //--- The roots
            for (int k = 0; k < n; k++)
            {
                float strong = strength[k], ground = trunk(0f);
                Vector3 Way(float a) => new(MathF.Sin(a), 0f, MathF.Cos(a));
                float thick = radius * form.Root * MathF.Sqrt(strong);
                float out0 = ground + radius * form.Swell * strong;                        //where the buttress meets the ground
                float length = (form.Reach * radius - out0) * Roll(0.7f, 0.5f) * strong;

                var points = new Vector3[stations];
                var girth = new float[stations];
                //Down inside the buttress's ridge, so it comes out of it flush and no tube stands stuck into a cone; the stations far enough
                //apart that its upper side does not fold over itself where it flattens out on the ground
                points[0] = Way(bearing[k]) * (ground * 0.55f) + new Vector3(0f, rise * 0.42f, 0f);
                points[1] = Way(bearing[k]) * MathHelper.Lerp(ground, out0, 0.05f) + new Vector3(0f, rise * 0.24f, 0f);
                points[2] = Way(bearing[k]) * MathHelper.Lerp(ground, out0, 0.45f) + new Vector3(0f, rise * 0.1f, 0f);
                girth[0] = thick * 0.3f;
                girth[1] = thick * 0.75f;
                girth[2] = thick;

                float heading = bearing[k], step = length / (stations - 4);
                Vector3 p = Way(heading) * out0;
                for (int i = 3; i < stations; i++)
                {
                    float share = (i - 3) / (stations - 4f);
                    girth[i] = thick * MathHelper.Lerp(1f, 0.3f, MathF.Pow(share, 0.75f));
                    points[i] = p + new Vector3(0f, Lie(share, girth[i]), 0f);
                    heading = MathHelper.Lerp(heading, bearing[k], 0.25f) + Roll(-WANDER, 2f * WANDER);
                    p += Way(heading) * step;
                }
                int rootFrom = v.Count;
                TubeGeometry.AddSweep(v, idx, detail.RootSides, points, girth, capStart: true, capEnd: true);
                Mark(rootFrom);

                //Half of them fork, the branch leaving from inside the root before it and going under from where that one has got to
                if (rng.NextDouble() > 0.6 || detail.ForkAt == 0) continue;
                int from = detail.ForkAt + rng.Next(2);
                float turned = (rng.Next(2) == 0 ? 1f : -1f) * Roll(0.55f, 0.35f);
                Vector3 along = points[from + 1] - points[from];
                heading = MathF.Atan2(along.X, along.Z) + turned;
                p = new Vector3(points[from].X, 0f, points[from].Z);
                var branch = new Vector3[5];
                var branchGirth = new float[branch.Length];
                for (int i = 0; i < branch.Length; i++)
                {
                    float share = i / (branch.Length - 1f);
                    branchGirth[i] = girth[from] * MathHelper.Lerp(0.85f, 0.35f, share);
                    branch[i] = i == 0 ? points[from] : p + new Vector3(0f, Lie(MathHelper.Lerp((from - 3) / (stations - 4f), 1f, share), branchGirth[i]), 0f);
                    p += Way(heading) * (step * 0.95f);
                    heading += Roll(-0.8f * WANDER, 1.6f * WANDER);
                }
                rootFrom = v.Count;
                TubeGeometry.AddSweep(v, idx, FORK_SIDES, branch, branchGirth, capStart: true, capEnd: true);
                Mark(rootFrom);
            }

            //The roots are told from the skin by their u, past 1 (Acacia.fx runs their furrows along them)
            void Mark(int from)
            {
                for (int i = from; i < v.Count; i++)
                    v[i] = new VertexPositionNormalTexture(v[i].Position, v[i].Normal, v[i].TextureCoordinate + new Vector2(2f, 0f));
            }

            //How a root lies at a share of its way out: on the ground where it leaves the buttress, sinking all the way, humping here and
            //there but never at its end, so what shows of it narrows to nothing before it ends (a tapered end left lying on the floor reads as
            //a spike, and one that comes up again as a chip of wood: the floor is no plane, so the last third goes well under it)
            float Lie(float share, float girth) =>
                girth * (MathHelper.Lerp(0.2f, -1.5f, share * share * (1.6f - 0.6f * share)) - 12f * MathF.Pow(MathF.Max(0f, share - 0.7f), 2f) + Roll(-HUMP, 2f * HUMP) * (1f - share));

            float reached = 0f;
            foreach (VertexPositionNormalTexture vertex in v) reached = MathF.Max(reached, vertex.Position.Length());
            return (v, idx, new BoundingSphere(Vector3.Zero, reached));
        }

        /// <summary>
        /// Where the foot of a planted tree stands (#1224): over the ground at its trunk, its Y along the trunk and its X and Z along
        /// the ground, so a leaned tree's roots do not lift off on one side and a hillside's are not buried on the other.
        /// </summary>
        /// <param name="tree">The tree's world matrix, its pivot under the ground (<see cref="ForestScatter.PlantedWorld"/>).</param>
        /// <param name="ground">The ground as it is drawn.</param>
        /// <param name="span">How far either side of the trunk the slope is taken over, at scale 1: about the roots' reach.</param>
        public static Matrix Stand(Matrix tree, Func<float, float, float> ground, float span)
        {
            var axis = new Vector3(tree.M21, tree.M22, tree.M23);
            float scale = axis.Length();

            //The axis where it comes out of the ground, not where it is planted
            float lift = (ground(tree.M41, tree.M43) - tree.M42) / axis.Y;
            float x = tree.M41 + axis.X * lift, z = tree.M43 + axis.Z * lift;

            float e = span * scale;
            float slopeX = (ground(x + e, z) - ground(x - e, z)) / (2f * e), slopeZ = (ground(x, z + e) - ground(x, z - e)) / (2f * e);

            var side = new Vector2(tree.M11, tree.M13);
            side *= scale / side.Length();

            Matrix stand = Matrix.Identity;
            (stand.M11, stand.M12, stand.M13) = (side.X, slopeX * side.X + slopeZ * side.Y, side.Y);
            (stand.M21, stand.M22, stand.M23) = (axis.X, axis.Y, axis.Z);
            (stand.M31, stand.M32, stand.M33) = (-side.Y, -slopeX * side.Y + slopeZ * side.X, side.X);
            (stand.M41, stand.M42, stand.M43) = (x, ground(x, z), z);
            return stand;
        }
    }
}
