using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The forest's bare wood as High and Ultra wear it in the plant material (#1224), as lists with no device: a spruce's whole stem
    /// and a stump with its sawn face. The hosts' renderer draws the same wood below those tiers, in another material
    /// (<see cref="ForestScatterRenderer"/>): the trunk there ends where the crown's stem begins, each in a flat colour of its own, and
    /// the step between the two was a black line across every spruce. Both are stood on a <see cref="RootFoot"/>.
    /// </summary>
    internal static class ForestWood
    {
        /// <summary>Sides of a stem and of a stump.</summary>
        public const int STEM_SIDES = 12, STUMP_SIDES = 16;

        /// <summary>
        /// The radius of a spruce's stem at a height over its pivot: the trunk's, a little wider at the foot, and the crown's stem from
        /// the trunk's top into the leader (<see cref="SpruceCrownGeometry.StemRadius"/>, which the boughs are rooted in).
        /// </summary>
        public static float SpruceRadius(SpruceWhorlPlan plan, float baseRadius, float y)
        {
            if (y >= plan.BaseY) return SpruceCrownGeometry.StemRadius(plan, y);
            float breast = plan.BaseY * BREAST;
            return y >= breast
                ? MathHelper.Lerp(baseRadius, plan.StemRadius, (y - breast) / (plan.BaseY - breast))
                : baseRadius * (1f + FOOT_FLARE * (1f - MathF.Max(y, 0f) / breast));
        }

        //Where the trunk has its own radius, as a share of its height (TreeMesh.ConiferTrunkProfile's), and how much wider it is at the ground
        private const float BREAST = 0.3f, FOOT_FLARE = 0.12f;

        /// <summary>
        /// A spruce's stem from under the ground to inside the leader, without the part nobody sees: the crown's dark inside
        /// (<see cref="SpruceCrownGeometry.ShadeProfileFor"/>) closes round it a hand over its lowest boughs and opens again near the top, and
        /// between the two (<see cref="Hidden"/>) a stem was shaded in full in every spruce of the wood and then drawn over. Two shut tubes.
        /// </summary>
        public static (List<VertexPositionNormalTexture> Vertices, List<short> Indices, BoundingSphere Bounds) SpruceStem(SpruceWhorlPlan plan, float baseRadius)
        {
            float leader = SpruceCrownGeometry.LeaderFoot(plan), breast = plan.BaseY * BREAST, top = leader + 0.45f * (plan.Top - leader);
            (float from, float to) = Hidden(plan);

            var v = new List<VertexPositionNormalTexture>();
            var idx = new List<short>();
            void Tube(params float[] heights)
            {
                var points = new Vector3[heights.Length];
                var radii = new float[heights.Length];
                for (int i = 0; i < heights.Length; i++)
                {
                    points[i] = new Vector3(0f, heights[i], 0f);
                    radii[i] = MathF.Max(SpruceRadius(plan, baseRadius, heights[i]), 0.004f);
                }
                TubeGeometry.AddSweep(v, idx, STEM_SIDES, points, radii, capStart: true, capEnd: true);
            }
            if (from > plan.BaseY + 0.05f) Tube(-0.4f * baseRadius, 0f, breast, plan.BaseY, from);
            else Tube(-0.4f * baseRadius, 0f, breast, from);
            Tube(to, leader, top);
            return (v, idx, new BoundingSphere(new Vector3(0f, 0.5f * top, 0f), 0.5f * top + 2f * baseRadius));
        }

        /// <summary>The heights between which the crown's dark inside has the stem well within it, at the detail whose inside is the thinner.</summary>
        internal static (float From, float To) Hidden(SpruceWhorlPlan plan)
        {
            List<LathePoint> inside = SpruceCrownGeometry.ShadeProfileFor(plan, SpruceDetail.Near);   //from its tip down to its floor
            float wobble = plan.WobbleAmplitude * SpruceDetail.Near.Shade, from = inside[^2].Y + INSIDE_CLEAR, to = from;
            for (int i = inside.Count - 2; i > 0; i--)
            {
                if (inside[i].Radius - wobble < 1.1f * SpruceCrownGeometry.StemRadius(plan, MathF.Max(inside[i].Y, plan.BaseY))) break;
                to = MathF.Max(to, inside[i].Y);
            }
            return (from, to);
        }

        //How far over the edge of the crown's dark inside the stem still goes on: what is seen past it from under the boughs
        private const float INSIDE_CLEAR = 0.35f;

        /// <summary>A stump's radius at a height: it narrows to <see cref="STUMP_TOP"/> of its foot's.</summary>
        public static float StumpRadius(float radius, float height, float y) =>
            radius * MathHelper.Lerp(1f, STUMP_TOP, MathF.Pow(Math.Clamp(y / height, 0f, 1f), 0.6f));

        private const float STUMP_TOP = 0.82f;

        /// <summary>How a stump stands (<see cref="RootFoot.STUMP"/>): its buttresses leave it below the saw's cut, however low that was.</summary>
        public static RootFoot.Form StumpForm(float radius, float height) =>
            RootFoot.STUMP with { Rise = MathF.Min(RootFoot.STUMP.Rise, 0.75f * height / radius) };

        //The sawn face: how far the saw was off level, how thick the bark stands round it and over it, and its year rings
        private const float SAW_TILT = 0.07f, BARK_THICKNESS = 0.1f, BARK_LIP = 0.035f, RING_TILT = 0.34f;
        private const int YEAR_RINGS = 9;

        /// <summary>
        /// A stump: its bark, up to a lip that stands a little over the sawn face and broken round it, and the face itself, a mesh of
        /// its own because it is another colour. The face's year rings are in its normals alone, every ring tipped the other way.
        /// </summary>
        public static (List<VertexPositionNormalTexture> Bark, List<short> BarkIndices, List<VertexPositionNormalTexture> Face, List<short> FaceIndices, BoundingSphere Bounds)
            Stump(float radius, float height, int seed)
        {
            var rng = new Random(seed);
            var bark = new List<VertexPositionNormalTexture>();
            var barkIdx = new List<short>();
            float tiltAt = (float)rng.NextDouble() * MathHelper.TwoPi;
            var lip = new float[STUMP_SIDES];
            for (int s = 0; s < STUMP_SIDES; s++) lip[s] = radius * BARK_LIP * (float)(rng.NextDouble() * 2.0 - 0.6);

            Vector3 Way(int s)
            {
                float a = MathHelper.TwoPi * (s % STUMP_SIDES) / STUMP_SIDES;
                return new Vector3(MathF.Sin(a), 0f, MathF.Cos(a));
            }
            float Saw(int s) => height + radius * SAW_TILT * MathF.Cos(MathHelper.TwoPi * (s % STUMP_SIDES) / STUMP_SIDES - tiltAt);

            //The flank, the lip's top, and down its inner side to the face: rings of one skin, the lip's edges hard
            float top = StumpRadius(radius, height, height), inner = top * (1f - BARK_THICKNESS);
            void Band(List<VertexPositionNormalTexture> v, List<short> idx, Func<int, Vector3> low, Func<int, Vector3> high, Func<int, Vector3> normal, Func<int, Vector3> normalHigh = null)
            {
                short b = (short)v.Count;
                for (int s = 0; s <= STUMP_SIDES; s++)
                {
                    v.Add(new VertexPositionNormalTexture(low(s), normal(s), new Vector2(s / (float)STUMP_SIDES, 0f)));
                    v.Add(new VertexPositionNormalTexture(high(s), (normalHigh ?? normal)(s), new Vector2(s / (float)STUMP_SIDES, 1f)));
                }
                for (int s = 0; s < STUMP_SIDES; s++)
                {
                    int i = b + s * 2;
                    idx.Add((short)i); idx.Add((short)(i + 1)); idx.Add((short)(i + 2));
                    idx.Add((short)(i + 2)); idx.Add((short)(i + 1)); idx.Add((short)(i + 3));
                }
            }

            float[] flank = { -0.4f * radius, 0f, height * 0.3f, height * 0.7f };
            Vector3 Flank(int ring, int s) => ring < flank.Length
                ? Way(s) * StumpRadius(radius, height, flank[ring]) + new Vector3(0f, flank[ring], 0f)
                : Lip(s, top);
            Vector3 Lip(int s, float at) => Way(s) * at + new Vector3(0f, Saw(s) + lip[s % STUMP_SIDES], 0f);
            Vector3 Face(int s, float share) => Way(s) * (inner * share) + new Vector3(0f, MathHelper.Lerp(height, Saw(s), share) - 0.5f * radius * BARK_LIP, 0f);
            for (int ring = 0; ring < flank.Length; ring++)
            {
                int r = ring;
                Band(bark, barkIdx, s => Flank(r, s), s => Flank(r + 1, s), Way);
            }
            Band(bark, barkIdx, s => Lip(s, top), s => Lip(s, inner), _ => Vector3.Up);
            Vector3 Under(int s) => Face(s, 1f) - new Vector3(0f, 0.04f * radius, 0f);
            Band(bark, barkIdx, s => Lip(s, inner), Under, s => -Way(s));
            short under = (short)bark.Count;
            for (int s = 0; s <= STUMP_SIDES; s++) bark.Add(new VertexPositionNormalTexture(Under(s), Vector3.Up, Vector2.Zero));
            TubeGeometry.AddFan(bark, barkIdx, under, STUMP_SIDES, new Vector3(0f, height - 0.1f * radius, 0f), Vector3.Up, reversed: false);
            short foot = (short)bark.Count;
            for (int s = 0; s <= STUMP_SIDES; s++) bark.Add(new VertexPositionNormalTexture(Flank(0, s), Vector3.Down, Vector2.Zero));
            TubeGeometry.AddFan(bark, barkIdx, foot, STUMP_SIDES, new Vector3(0f, flank[0], 0f), Vector3.Down, reversed: true);

            //The face, its rings close at the bark and wide at the heart, shut underneath (the bark is shut under it)
            short RimOf(List<VertexPositionNormalTexture> v)
            {
                short b = (short)v.Count;
                for (int s = 0; s <= STUMP_SIDES; s++) v.Add(new VertexPositionNormalTexture(Face(s, 1f), Vector3.Down, Vector2.Zero));
                return b;
            }
            var face = new List<VertexPositionNormalTexture>();
            var faceIdx = new List<short>();
            Vector3 level = Vector3.Normalize(new Vector3(-SAW_TILT * MathF.Sin(tiltAt), 1f, -SAW_TILT * MathF.Cos(tiltAt)));
            for (int ring = 0; ring < YEAR_RINGS; ring++)
            {
                float outer = 1f - MathF.Pow(ring / (float)YEAR_RINGS, 1.3f), next = 1f - MathF.Pow((ring + 1) / (float)YEAR_RINGS, 1.3f);
                float lean = (ring % 2 == 0 ? RING_TILT : -RING_TILT) * (0.6f + 0.4f * (float)rng.NextDouble());
                Band(face, faceIdx, s => Face(s, outer), s => Face(s, next), s => Vector3.Normalize(level + Way(s) * lean));
            }
            TubeGeometry.AddFan(face, faceIdx, RimOf(face), STUMP_SIDES, Face(0, 0f) - new Vector3(0f, 0.02f * radius, 0f), Vector3.Down, reversed: true);
            return (bark, barkIdx, face, faceIdx, new BoundingSphere(new Vector3(0f, 0.4f * height, 0f), height + radius));
        }
    }
}
