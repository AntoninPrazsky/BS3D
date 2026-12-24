using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// <b>The roots of a meadow tree, laid along the ground it is planted on</b> (#1416), and what its trunk's foot lacks
    /// to reach it. The willows stand on a bank that falls to the pond: the roots were straight runs rolled with the tree,
    /// so over that bank their tips ended in the air, "like fingers", and so did some root of almost every old tree on the
    /// rise. No root ends in the air and no part of a trunk's foot does, whatever the ground under it.
    /// <para>
    /// <b>A mesh of its own for every planted tree.</b> The trees' wood is one mesh a kind, instanced; the ground is not the
    /// same under any two of them. A tree's roots are a few hundred triangles, so each planted tree gets its own (two
    /// buckets on its instance, in the bark's colours), and the shared wood carries none.
    /// </para>
    /// <para>
    /// <b>Down only, and only where needed.</b> A root keeps its plan and its way out of the trunk; past the trunk's flare
    /// it is brought down to lie in the ground under it (<see cref="Path"/>). Where the ground is at its own height or
    /// higher the root is the straight run it was, buried deeper on the uphill side, so on level ground nothing differs.
    /// </para>
    /// </summary>
    internal static class MeadowTreeRoots
    {
        /// <summary>A surface root as rolled with its tree: the way it runs from the trunk (level, unit), where it starts inside
        /// the trunk and where its tip is, in the tree's own frame.</summary>
        internal readonly record struct Run(Vector3 Dir, Vector3 From, Vector3 To);

        /// <summary>The roots as lists, with no device: what <see cref="Build"/> makes and a planting uploads.</summary>
        internal sealed class Geometry
        {
            public readonly List<VertexPositionNormalTexture> Vertices = new(), FineVertices = new();
            public readonly List<short> Indices = new(), FineIndices = new();

            /// <summary>The line each root was swept along and its radii, the coarse wood's and the fine wood's.</summary>
            public readonly List<(Vector3[] Points, float[] Radii)> Coarse = new(), Fine = new();

            /// <summary>How far under the trunk's own foot the ground falls somewhere round it, and so how far down the foot
            /// is carried: 0 for most trees.</summary>
            public float FootDepth;

            public BoundingSphere Bounds;
        }

        //A root's radius where it leaves the trunk and at its tip, and the fine one's inside the trunk and half way out, in
        //trunk radii
        private const float RADIUS = 0.42f, TIP = 0.1f, FINE_INSIDE = 0.45f, FINE_MIDDLE = 0.25f;

        //How high the fine root arches at its middle, as a share of its length
        private const float FINE_BOW = 0.08f;

        //The sides of a root's tube, coarse and fine, and of the foot's skirt (the coarse trunk's own)
        private const int SIDES = 7, FINE_SIDES = 8, FOOT_SIDES = 12;

        //Where a root that follows the ground is stationed, as shares of its way from the trunk to its tip, and how far over
        //the ground its axis may run at each, in its own radii there (the tip's is under zero: its ring wholly in the earth).
        //The first two stations are in the trunk's flare, where a root stands out of the bark, and are not held down
        private static readonly float[] STATIONS = { 0f, 0.25f, 0.5f, 0.75f, 1f };
        private static readonly float[] LIFT = { 0f, 0f, 1f, 0.5f, -1f };
        private const int FIRST_HELD = 2;

        //How far under the ground a root's tip is carried past its own radius, and how far round the tip the ground is asked
        //for, in trunk radii: the drawn ground steps at the water's edge, and the patch's triangles miss such a step by a tenth
        //of a unit or so, which left a tip showing
        private const float BURY = 0.12f, TIP_REACH = 0.5f;

        //The foot's skirt, in trunk radii: its radius under the trunk's foot and where its top stands inside the flare, and
        //how far under the lowest ground round it it ends
        private const float SKIRT_GIRTH = 1.65f, SKIRT_TOP_GIRTH = 1.3f, SKIRT_UNDER = 0.05f;

        /// <summary>
        /// The roots of a tree of trunk radius <paramref name="trunk"/> over <paramref name="ground"/>.
        /// </summary>
        /// <param name="ground">The ground's height under a point of the tree's own frame (x, z), in that frame's units; null for
        /// level ground, where every root is the straight run it was rolled as (the old rule, which the tests measure against).</param>
        public static Geometry Build(IReadOnlyList<Run> runs, float trunk, Func<float, float, float> ground)
        {
            var g = new Geometry();

            foreach (Run run in runs)
            {
                //The coarse wood's: straight, or along the ground
                Vector3[] points = Path(run.From, run.To, trunk * RADIUS, trunk * TIP, ground) ?? new[] { run.From, run.To };
                var radii = new float[points.Length];
                for (int k = 0; k < radii.Length; k++)
                    radii[k] = MathHelper.Lerp(trunk * RADIUS, trunk * TIP, points.Length == 2 ? k : STATIONS[k]);
                TubeGeometry.AddSweep(g.Vertices, g.Indices, SIDES, points, radii, capStart: true, capEnd: true);
                g.Coarse.Add((points, radii));

                //The fine wood's: out of the flare from inside it, arched over the coarse line to its tip
                Vector3 inside = run.Dir * (trunk * 0.35f) + new Vector3(0f, trunk * 1.25f, 0f);
                float bow = Vector3.Distance(run.From, run.To) * FINE_BOW;
                Vector3[] path = Path(run.From, run.To, trunk * RADIUS, trunk * TIP, ground, bow);
                if (path == null)
                {
                    points = new[] { inside, run.From, Vector3.Lerp(run.From, run.To, 0.5f) + new Vector3(0f, bow, 0f), run.To };
                    radii = new[] { trunk * FINE_INSIDE, trunk * RADIUS, trunk * FINE_MIDDLE, trunk * TIP };
                }
                else
                {
                    points = new Vector3[path.Length + 1];
                    radii = new float[path.Length + 1];
                    points[0] = inside;
                    radii[0] = trunk * FINE_INSIDE;
                    for (int k = 0; k < path.Length; k++)
                    {
                        points[k + 1] = path[k];
                        radii[k + 1] = MathHelper.Lerp(trunk * RADIUS, trunk * TIP, STATIONS[k]);
                    }
                }
                TubeGeometry.AddSweep(g.FineVertices, g.FineIndices, FINE_SIDES, points, radii, capStart: true, capEnd: true);
                g.Fine.Add((points, radii));
            }

            if (ground != null) AddFoot(g, trunk, ground);

            var bounds = new List<Vector3>(g.Vertices.Count + g.FineVertices.Count);
            foreach (VertexPositionNormalTexture v in g.Vertices) bounds.Add(v.Position);
            foreach (VertexPositionNormalTexture v in g.FineVertices) bounds.Add(v.Position);
            g.Bounds = BoundingSphere.CreateFromPoints(bounds);
            return g;
        }

        /// <summary>
        /// The line of a root from <paramref name="from"/> (inside the trunk) to <paramref name="to"/> over
        /// <paramref name="ground"/>, or null where the run as rolled already lies on it. The line keeps its plan and only ever
        /// goes down: each station past the flare is at most <see cref="LIFT"/> radii over the lowest ground under it, the
        /// tip wholly under it.
        /// </summary>
        /// <param name="bow">The straight run's middle lifted by this much (the fine wood's arch), 0 for none.</param>
        private static Vector3[] Path(Vector3 from, Vector3 to, float fromRadius, float toRadius, Func<float, float, float> ground,
            float bow = 0f)
        {
            if (ground == null) return null;

            var path = new Vector3[STATIONS.Length];
            bool brought = false;
            for (int k = 0; k < path.Length; k++)
            {
                float t = STATIONS[k];
                Vector3 p = Vector3.Lerp(from, to, t) + new Vector3(0f, bow * 4f * t * (1f - t), 0f);
                if (k >= FIRST_HELD)
                {
                    float radius = MathHelper.Lerp(fromRadius, toRadius, t);
                    bool tip = k == path.Length - 1;
                    float limit = Lowest(ground, p.X, p.Z, tip ? TIP_REACH * toRadius / TIP : radius) + LIFT[k] * radius
                        - (tip ? BURY * toRadius / TIP : 0f);
                    if (p.Y > limit) { p.Y = limit; brought = true; }
                }
                path[k] = p;
            }

            return brought ? path : null;
        }

        //The lowest ground at a point and a radius round it
        private static float Lowest(Func<float, float, float> ground, float x, float z, float radius)
        {
            float lowest = ground(x, z);
            for (int s = 0; s < 8; s++)
                lowest = MathF.Min(lowest, ground(x + radius * MathF.Cos(s * MathHelper.PiOver4), z + radius * MathF.Sin(s * MathHelper.PiOver4)));
            return lowest;
        }

        //The trunk's foot ends flat at MeadowTreeMesh.STEM_FOOT_Y. Where the ground round it is lower than that, a skirt
        //carries the flare down under it, in both woods: hidden in the earth everywhere else
        private static void AddFoot(Geometry g, float trunk, Func<float, float, float> ground)
        {
            float foot = MeadowTreeMesh.STEM_FOOT_Y, girth = trunk * MeadowTreeMesh.STEM_FOOT_GIRTH;
            float lowest = float.MaxValue;
            for (int s = 0; s < 24; s++)
            {
                float a = MathHelper.TwoPi * s / 24f;
                lowest = MathF.Min(lowest, ground(MathF.Cos(a) * girth, MathF.Sin(a) * girth));
            }
            if (lowest >= foot) return;

            g.FootDepth = foot - lowest;
            var points = new[] { new Vector3(0f, lowest - SKIRT_UNDER * trunk, 0f), new Vector3(0f, foot, 0f), Vector3.Zero };
            var radii = new[] { trunk * SKIRT_GIRTH, trunk * SKIRT_GIRTH, trunk * SKIRT_TOP_GIRTH };
            TubeGeometry.AddSweep(g.Vertices, g.Indices, FOOT_SIDES, points, radii, capStart: true, capEnd: true);
            TubeGeometry.AddSweep(g.FineVertices, g.FineIndices, FOOT_SIDES, points, radii, capStart: true, capEnd: true);
        }
    }
}
