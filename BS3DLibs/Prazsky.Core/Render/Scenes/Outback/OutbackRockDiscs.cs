using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The outback's formations drawn as geometry of their own (#967): one polar disc mesh, instanced over every
    /// formation's footprint (<see cref="TerrainMirror.OutbackFootprints"/>) and displaced in <c>Outback.fx</c>'s
    /// <c>OutbackRock</c> by the whole height field, where the plain's camera grid and far ring carry the swell alone. See "One height field, two kinds of mesh" in docs/scenes/outback.md.
    /// <para>
    /// <b>Why the formations left the camera grid.</b> A near-vertical wall needs several vertices across its fall, and
    /// the grid's 2.5-unit cells held a wall no narrower than 0.30 of a formation's radius; past the grid (some 500 units
    /// from the lens) the far ring's 432 cells round the arena are about fifteen pixels each at 1080p, so a far
    /// formation came out as a flat-topped trapezoid with 45-degree sides, the "hats" of #967. The disc puts its rings
    /// where the formation is, at every distance.
    /// </para>
    /// <para>
    /// <b>Detail by distance from the arena and by tier</b>, the split chosen once at build: a monolith near the play
    /// area takes the fine disc on High and Ultra (<see cref="SceneRenderer.FineMeshes"/>) and the coarse one below, a
    /// far one the coarse; the boulders take discs of their own. <b>Only the footprints in the view are drawn</b>: each
    /// frame they are tested against the camera's frustum and copied into a dynamic instance buffer (most of them stand
    /// behind or beside the lens, and a disc's vertex shader runs the whole height field). Each instance is the ellipse
    /// a hair larger than the footprint (the rim's chords circumscribe it, plus <see cref="RIM_PAD"/>), so the formation's
    /// foot lies wholly on it.
    /// </para>
    /// <para>
    /// <b>The pixels read the formations' shapes off an atlas baked once</b> (#1227, <see cref="BakeShapes"/>), a tile a
    /// footprint over the very disc its mesh is: the land's slope, the gullies and how much of it is rock. Evaluating the six
    /// kinds at three points a pixel for the normal cost 4.7 ms of a 10.5 ms frame.
    /// </para>
    /// <para>
    /// <b>Each pixel of a monolith is shaded once where the scene supersamples</b> (#1137, <see cref="Draw"/> with a depth
    /// pass). The discs are drawn two-sided, so a loaf's far wall and whatever one formation hides of another were shaded
    /// before what hides them, and the rock's program is the dearest of the scene, and it may discard, so nothing in its own draw was rejected early. On High and Ultra the
    /// monoliths' depth is laid first (<c>OutbackRockDepth</c>: their own vertex program, no colour), and they are then
    /// shaded on it with <see cref="DepthStencilState.DepthRead"/>: a hidden pixel fails the test before the program runs.
    /// The program's one cut is a boulder's (it gives way where a monolith's footprint overlaps its own) and never fires on
    /// a monolith, so the depth pass makes none and the laid depth is the only judge of what is drawn there: it is laid for
    /// the monoliths alone, and must stay so. The boulders are one pass on every tier,
    /// so their cut keeps one judge, their own program, not two compiled apart (#1130). <b>The picture is the one pass's,
    /// bit for bit</b>: the groups are shaded in their order either way, and a pixel keeps the last fragment drawn at the
    /// nearest depth (the test is <c>LessEqual</c>), which laying some of the depth first does not change. Below the
    /// supersampling tiers, and on OpenGL ES (no depth twin is compiled there), every formation is the one pass it always
    /// was, as every terrain grid is (<see cref="TerrainGridCache"/> says why).
    /// </para>
    /// </summary>
    internal sealed class OutbackRockDiscs : IDisposable
    {
        //Segments round and rings out: the fine monolith disc puts about a unit between rings across a loaf's wall and
        //1.6 between segments round it; the boulders are 7 units tall on a 12-unit footprint
        private const int MONOLITH_FINE_SEGMENTS = 160, MONOLITH_FINE_RINGS = 80;
        private const int MONOLITH_COARSE_SEGMENTS = 96, MONOLITH_COARSE_RINGS = 40;
        private const int OUTCROP_NEAR_SEGMENTS = 48, OUTCROP_NEAR_RINGS = 16;
        private const int OUTCROP_FAR_SEGMENTS = 24, OUTCROP_FAR_RINGS = 8;

        //Where the finer discs stop, from the arena: past it a formation is a few hundred pixels across at most
        private const float MONOLITH_NEAR_RADIUS = 650f;
        private const float OUTCROP_NEAR_RADIUS = 450f;

        /// <summary>How far out formations are drawn: the far ring's own reach (FarField.FAR_RING_OUTER) less a footprint,
        /// past which the land has faded into the sky. <c>Outback.fx</c>'s ROCK_FADE_END is this.</summary>
        public const float SEARCH_RADIUS = 1450f;

        //World units the disc reaches past its footprint, over the chords' circumscription
        private const float RIM_PAD = 0.5f;

        //What a footprint's culling sphere reaches above the plain: the tallest formation, a cluster's dome included
        private const float CULL_HEIGHT = 60f;

        /// <summary>
        /// The atlas of the formations' shapes (#1227, <c>Outback.fx</c>'s <c>RockShapes</c>), a side of it and a tile's of each of the
        /// groups, in texels at High and Ultra; half as many a side below. A monolith near the play area is read 0.8 of a unit apart
        /// at most (the longest is 211 units across), where its slope is taken over 1.2.
        /// </summary>
        internal const int ATLAS = 2048;
        private const int MONOLITH_NEAR_TILE = 256, MONOLITH_FAR_TILE = 128, OUTCROP_NEAR_TILE = 64, OUTCROP_FAR_TILE = 32;

        private readonly GraphicsDevice _device;
        private readonly Mesh _monolithFine, _monolithCoarse, _outcropNear, _outcropFar;
        private readonly VertexBuffer _allInstances, _tileCorners;
        private readonly IndexBuffer _tileIndices;
        private readonly Group[] _groups;
        private readonly BoundingFrustum _frustum = new(Matrix.Identity);

        public OutbackRockDiscs(GraphicsDevice device, OutbackSceneConfig config)
        {
            _device = device;
            List<TerrainMirror.Footprint> footprints = TerrainMirror.OutbackFootprints(config, SEARCH_RADIUS);
            float plainY = config.Terrain.LevelY;
            Vector3[][] tiles = LayTiles(footprints);

            _monolithFine = new Mesh(device, MONOLITH_FINE_SEGMENTS, MONOLITH_FINE_RINGS);
            _monolithCoarse = new Mesh(device, MONOLITH_COARSE_SEGMENTS, MONOLITH_COARSE_RINGS);
            _outcropNear = new Mesh(device, OUTCROP_NEAR_SEGMENTS, OUTCROP_NEAR_RINGS);
            _outcropFar = new Mesh(device, OUTCROP_FAR_SEGMENTS, OUTCROP_FAR_RINGS);

            //Near first: the depth test then rejects what the near formations hide. The order is also the picture's (see the
            //class), so it is not changed lightly
            _groups = new[]
            {
                new Group(device, Of(footprints, 0), plainY, outcrop: false, _monolithFine, _monolithCoarse, tiles[0]),
                new Group(device, Of(footprints, 1), plainY, outcrop: true, _outcropNear, _outcropNear, tiles[1]),
                new Group(device, Of(footprints, 2), plainY, outcrop: false, _monolithCoarse, _monolithCoarse, tiles[2]),
                new Group(device, Of(footprints, 3), plainY, outcrop: true, _outcropFar, _outcropFar, tiles[3]),
            };

            //Every instance there is, for the bake, and the quad it draws into each one's tile
            var all = new List<RockInstance>();
            foreach (Group group in _groups) all.AddRange(group.All);
            _allInstances = new VertexBuffer(device, RockInstance.Declaration, all.Count, BufferUsage.WriteOnly);
            _allInstances.SetData(all.ToArray());
            _tileCorners = new VertexBuffer(device, Mesh.Declaration, 4, BufferUsage.WriteOnly);
            _tileCorners.SetData(new[] { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f) });
            _tileIndices = new IndexBuffer(device, IndexElementSize.SixteenBits, 6, BufferUsage.WriteOnly);
            _tileIndices.SetData(new short[] { 0, 1, 2, 2, 1, 3 });
        }

        //The group a footprint is drawn in, the order they are drawn in
        private static int GroupOf(TerrainMirror.Footprint f) => f.Outcrop
            ? f.Centre.Length() <= OUTCROP_NEAR_RADIUS ? 1 : 3
            : f.Centre.Length() <= MONOLITH_NEAR_RADIUS ? 0 : 2;

        private static TerrainMirror.Footprint[] Of(List<TerrainMirror.Footprint> footprints, int group) =>
            footprints.FindAll(f => GroupOf(f) == group).ToArray();

        /// <summary>
        /// Where in the atlas every footprint's tile lies, by group: its middle and half its side, in the atlas' own 0..1. The
        /// tiles are laid along a Z-order curve, the largest first, so each lies on a multiple of its own side and none overlaps.
        /// </summary>
        internal static Vector3[][] LayTiles(List<TerrainMirror.Footprint> footprints)
        {
            var tiles = new Vector3[4][];
            int next = 0;    //in cells of the smallest tile's side
            foreach ((int group, int side) in new[] { (0, MONOLITH_NEAR_TILE), (2, MONOLITH_FAR_TILE), (1, OUTCROP_NEAR_TILE), (3, OUTCROP_FAR_TILE) })
            {
                int cells = side / OUTCROP_FAR_TILE;
                tiles[group] = new Vector3[Of(footprints, group).Length];
                for (int i = 0; i < tiles[group].Length; i++, next += cells * cells)
                {
                    int x = 0, y = 0;
                    for (int bit = 0; bit < 15; bit++)
                    {
                        x |= (next >> (2 * bit) & 1) << bit;
                        y |= (next >> (2 * bit + 1) & 1) << bit;
                    }

                    float half = 0.5f * side / ATLAS;
                    tiles[group][i] = new Vector3((float)(x * OUTCROP_FAR_TILE) / ATLAS + half, (float)(y * OUTCROP_FAR_TILE) / ATLAS + half, half);
                }
            }

            if (next > ATLAS / OUTCROP_FAR_TILE * (ATLAS / OUTCROP_FAR_TILE))
                throw new InvalidOperationException($"the formations' tiles take {next} cells, more than the atlas of {ATLAS} has");

            return tiles;
        }

        /// <summary>
        /// Draws <paramref name="bake"/> (<c>OutbackShapeBake</c> or <c>OutbackShapeSlope</c>) over every formation's tile, into the
        /// target the caller has bound. Once, and again when the tier changes the atlas' size: nothing it reads ever changes.
        /// </summary>
        public void BakeShapes(EffectPass bake)
        {
            InstanceBinding.Set(_device, _tileCorners, 0, _allInstances, 0);
            _device.Indices = _tileIndices;
            bake.Apply();
            _device.DrawInstanced(PrimitiveType.TriangleList, 0, 0, 2, _allInstances.VertexCount);
        }

        /// <summary>
        /// Picks the footprints in <paramref name="viewProjection"/>'s frustum and uploads them, at the detail
        /// <paramref name="fine"/> asks for. Once a frame, before <see cref="Draw"/>; no allocation.
        /// </summary>
        public void Cull(Matrix viewProjection, bool fine)
        {
            _frustum.Matrix = viewProjection;
            foreach (Group group in _groups) group.Cull(_frustum, fine);
        }

        /// <summary>
        /// Draws what <see cref="Cull"/> picked with <paramref name="rock"/>, the effect's per-frame parameters already
        /// pushed by the terrain pass (whose states, opaque and two-sided, are current). With <paramref name="monolithDepth"/>,
        /// the same vertex program's depth alone (#1137), the monoliths' depth is laid first and they are shaded on it
        /// without writing it: see the class. The depth state is put back as it was found, and it has to have been
        /// <see cref="DepthStencilState.Default"/> for the depth to be laid.
        /// </summary>
        public void Draw(EffectPass rock, EffectPass monolithDepth)
        {
            if (monolithDepth != null)
            {
                BlendState blend = _device.BlendState;
                _device.BlendState = TerrainGridCache.DEPTH_ONLY;

                //⚠ The monoliths alone: the depth pass makes no cut, which is right only where the rock's cut never fires
                //(TerrainDepthTwinSourceTests holds this loop, the DepthRead below and the flag Group.Cull writes)
                foreach (Group group in _groups)
                    if (!group.Outcrop) DrawGroup(group, monolithDepth);
                _device.BlendState = blend;
            }

            //Shaded in the groups' own order whether or not the depth was laid: see the class
            DepthStencilState depth = _device.DepthStencilState;
            foreach (Group group in _groups)
            {
                _device.DepthStencilState = monolithDepth != null && !group.Outcrop ? DepthStencilState.DepthRead : depth;
                DrawGroup(group, rock);
            }

            _device.DepthStencilState = depth;
        }

        private void DrawGroup(Group group, EffectPass pass)
        {
            if (group.Visible == 0) return;

            InstanceBinding.Set(_device, group.Drawn.Vertices, 0, group.Instances, 0);
            _device.Indices = group.Drawn.Indices;
            pass.Apply();
            _device.DrawInstanced(PrimitiveType.TriangleList, 0, 0, group.Drawn.Primitives, group.Visible);
        }

        public void Dispose()
        {
            foreach (Group group in _groups) group.Dispose();
            _allInstances.Dispose();
            _tileCorners.Dispose();
            _tileIndices.Dispose();
            _monolithFine.Dispose();
            _monolithCoarse.Dispose();
            _outcropNear.Dispose();
            _outcropFar.Dispose();
        }

        /// <summary>The unit disc at one detail: a centre and rings of segments, evenly spaced out to 1.</summary>
        private sealed class Mesh : IDisposable
        {
            public readonly VertexBuffer Vertices;
            public readonly IndexBuffer Indices;
            public readonly int Primitives;

            /// <summary>1/cos(pi/segments): the rim's chords lie inside the circle through its vertices, and scaled out by
            /// this they circumscribe the footprint.</summary>
            public readonly float Circumscribe;

            public static readonly VertexDeclaration Declaration = new(new VertexElement(0, VertexElementFormat.Vector2, VertexElementUsage.Position, 0));

            public Mesh(GraphicsDevice device, int segments, int rings)
            {
                //Drawn two-sided like every terrain grid, so the winding does not matter: a height-field patch, open by nature
                var vertices = new Vector2[1 + rings * segments];
                for (int ring = 1; ring <= rings; ring++)
                {
                    float u = ring / (float)rings;
                    for (int s = 0; s < segments; s++)
                    {
                        float angle = MathHelper.TwoPi * s / segments;
                        vertices[1 + (ring - 1) * segments + s] = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * u;
                    }
                }

                var indices = new List<short>(segments * 6 * rings);
                for (int s = 0; s < segments; s++)
                {
                    indices.Add(0);
                    indices.Add((short)(1 + s));
                    indices.Add((short)(1 + (s + 1) % segments));
                }

                for (int ring = 1; ring < rings; ring++)
                {
                    int inner = 1 + (ring - 1) * segments, outer = 1 + ring * segments;
                    for (int s = 0; s < segments; s++)
                    {
                        int next = (s + 1) % segments;
                        short a = (short)(inner + s), b = (short)(inner + next), c = (short)(outer + s), d = (short)(outer + next);
                        indices.Add(a); indices.Add(c); indices.Add(b);
                        indices.Add(b); indices.Add(c); indices.Add(d);
                    }
                }

                Primitives = indices.Count / 3;
                Circumscribe = 1f / MathF.Cos(MathF.PI / segments);
                Vertices = new VertexBuffer(device, Declaration, vertices.Length, BufferUsage.WriteOnly);
                Vertices.SetData(vertices);
                Indices = new IndexBuffer(device, IndexElementSize.SixteenBits, indices.Count, BufferUsage.WriteOnly);
                Indices.SetData(indices.ToArray());
            }

            public void Dispose()
            {
                Vertices.Dispose();
                Indices.Dispose();
            }
        }

        /// <summary>The footprints of one kind that take one pair of meshes (High's and below), and the frame's visible share of them.</summary>
        private sealed class Group : IDisposable
        {
            private readonly BoundingSphere[] _bounds;
            private readonly RockInstance[] _visible;
            private readonly Mesh _fine, _coarse;

            /// <summary>Every one of them, seen or not.</summary>
            public readonly RockInstance[] All;

            public readonly DynamicVertexBuffer Instances;
            public Mesh Drawn;
            public int Visible;

            /// <summary>Boulders, which the program cuts where a monolith's footprint overlaps theirs; else monoliths, which it
            /// never cuts.</summary>
            public readonly bool Outcrop;

            public Group(GraphicsDevice device, TerrainMirror.Footprint[] footprints, float plainY, bool outcrop, Mesh fine, Mesh coarse, Vector3[] tiles)
            {
                Outcrop = outcrop;

                //One size for both meshes, the coarser's: the tile is laid over the instance's own disc, and one bake serves both
                float scale = MathF.Max(fine.Circumscribe, coarse.Circumscribe);
                All = new RockInstance[footprints.Length];
                _bounds = new BoundingSphere[footprints.Length];
                for (int i = 0; i < footprints.Length; i++)
                {
                    TerrainMirror.Footprint f = footprints[i];
                    float reach = f.SemiLong + RIM_PAD;
                    _bounds[i] = new BoundingSphere(new Vector3(f.Centre.X, plainY + CULL_HEIGHT * 0.5f, f.Centre.Y),
                        MathF.Sqrt(reach * reach + CULL_HEIGHT * CULL_HEIGHT * 0.25f) * scale);
                    All[i] = new RockInstance(
                        new Vector4(f.Centre.X, f.Centre.Y, f.Axis.X, f.Axis.Y),
                        new Vector4(f.SemiLong * scale + RIM_PAD, f.SemiShort * scale + RIM_PAD, Outcrop ? 1f : 0f, f.Number),
                        new Vector4((float)f.Kind, f.Tint, f.Phase, f.Beds),
                        new Vector4(tiles[i], 0f));
                }

                _visible = new RockInstance[Math.Max(footprints.Length, 1)];
                _fine = fine;
                _coarse = coarse;
                Drawn = fine;
                Instances = new DynamicVertexBuffer(device, RockInstance.Declaration, _visible.Length, BufferUsage.WriteOnly);
            }

            public void Cull(BoundingFrustum frustum, bool fine)
            {
                Drawn = fine ? _fine : _coarse;
                Visible = 0;

                for (int i = 0; i < All.Length; i++)
                    if (frustum.Contains(_bounds[i]) != ContainmentType.Disjoint) _visible[Visible++] = All[i];

                if (Visible > 0) Instances.SetData(_visible, 0, Visible, SetDataOptions.Discard);
            }

            public void Dispose() => Instances.Dispose();
        }

        /// <summary>A footprint: its centre and long axis in world XZ; its two semi-axes, whether it is a boulder and its number; its
        /// kind, tint, phase and beds; its tile of the atlas.</summary>
        private readonly struct RockInstance : IVertexType
        {
            public readonly Vector4 Placement;
            public readonly Vector4 Size;
            public readonly Vector4 Formation;
            public readonly Vector4 Tile;

            public RockInstance(Vector4 placement, Vector4 size, Vector4 formation, Vector4 tile)
            {
                Placement = placement;
                Size = size;
                Formation = formation;
                Tile = tile;
            }

            public static readonly VertexDeclaration Declaration = new(
                new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 1),
                new VertexElement(16, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 2),
                new VertexElement(32, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 3),
                new VertexElement(48, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 4));

            VertexDeclaration IVertexType.VertexDeclaration => Declaration;
        }
    }
}
