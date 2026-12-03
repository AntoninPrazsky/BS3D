using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The daytime forest's far stand on High and Ultra (#962, <see cref="ForestFarStandConfig"/>): the wood on the hills past
    /// the planted trees, out to the last ridges in the haze, as the planted wood's own trees at 90 to 250 triangles: spruces
    /// (<see cref="StandSpruceMesh"/>, the aurora's) and broadleaves (<see cref="StandBroadleafMesh"/>) by the ten thousand, each of
    /// one of the planted variants' proportions (<see cref="StandTree"/>), each kind at a near and a far detail, through
    /// <c>Forest.fx</c>'s <c>ForestStand</c>, which lights and hazes them as the floor under them is. Before it
    /// the trees stopped at 340 units and the hills carried the forest as a painted canopy colour, which from the play
    /// camera read as bare green hills. It casts no shadow (the sun's map does not reach it) and is in no planting a host reads.
    /// </summary>
    internal sealed class ForestFarStand : IDisposable
    {
        private readonly GraphicsDevice _device;
        private readonly Effect _effect;
        private readonly EffectTechnique _technique;
        private readonly EffectParameter _albedo, _bark, _tipLight;
        private readonly Vector3 _spruceColor, _broadleafColor, _spruceBark, _broadleafBark;
        private readonly float _tip;

        //The six draws: a spruce near and far (one mesh, its variants are its instances' proportions), then the broadleaves, whose two
        //rolls of clumps are a mesh each, near and far, so a ridge is not one tree stamped out a thousand times
        private readonly IProceduralMesh[] _meshes;
        private readonly VertexBuffer[] _instances;
        private readonly int[] _counts;

        private const int BROADLEAVES = 2, DRAWS = 6;

        //A draw's index: kind, detail (0 near, 1 far), and a broadleaf's roll (0, 1)
        private static int DrawOf(bool broadleaf, bool far, int roll) => broadleaf ? BROADLEAVES + (far ? 2 : 0) + roll : far ? 1 : 0;

        //The same draw's mesh in the near ring's detail: the same roll of the same kind
        private static int NearerOf(int draw) => draw < BROADLEAVES ? 0 : BROADLEAVES + (draw - BROADLEAVES) % 2;

        //The cells the planted wood stands in: the stand never puts a tree inside one (the aurora's rule)
        private const float TAKEN_CELL = 7f;

        /// <summary>How many trees the stand planted, all the draws together (for a test and the run log).</summary>
        public int Count { get; }

        /// <summary>How many triangles the whole stand is on High.</summary>
        public long Triangles { get; }

        public ForestFarStand(GraphicsDevice device, Effect forestEffect, ForestSceneConfig config, ForestScatter planting)
        {
            _device = device;
            _effect = forestEffect;
            _technique = forestEffect.Techniques["ForestStand"];
            _albedo = forestEffect.Parameters["StandAlbedo"];
            _bark = forestEffect.Parameters["StandBark"];
            _tipLight = forestEffect.Parameters["StandTipLight"];

            ForestFarStandConfig stand = config.FarStand;
            _spruceColor = stand.SpruceColor.ToVector3();
            _broadleafColor = stand.BroadleafColor.ToVector3();
            _tip = stand.TipLight;
            _spruceBark = config.Trees.TrunkColor.ToVector3();
            _broadleafBark = ForestDressing.BARK;

            _meshes = new IProceduralMesh[]
            {
                StandSpruceMesh.Near(device), StandSpruceMesh.Far(device),
                StandBroadleafMesh.Near(device, StandBroadleafMesh.ROLLS[0]), StandBroadleafMesh.Near(device, StandBroadleafMesh.ROLLS[1]),
                StandBroadleafMesh.Far(device, StandBroadleafMesh.ROLLS[0]), StandBroadleafMesh.Far(device, StandBroadleafMesh.ROLLS[1]),
            };

            List<StandTree>[] planted = Plant(config, planting);
            _instances = new VertexBuffer[planted.Length];
            _counts = new int[planted.Length];
            _cells = new InstanceCells[planted.Length];
            for (int k = 0; k < planted.Length; k++)
            {
                StandTree[] laid = LaidOut(planted[k], k < BROADLEAVES ? StandSpruceMesh.WIDEST : StandBroadleafMesh.WIDEST, out _cells[k]);
                _counts[k] = laid.Length;
                _instances[k] = new VertexBuffer(device, StandTree.Declaration, Math.Max(laid.Length, 1), BufferUsage.WriteOnly);
                if (laid.Length > 0) _instances[k].SetData(laid);
                Count += laid.Length;
                Triangles += (long)laid.Length * _meshes[k].PrimitiveCount;
            }
        }

        //Each draw's instances laid out by sector round the axis (#1099), so a draw sends the sectors the lens looks across:
        //from the play camera about a quarter of the ring, and the stand is ten thousand trees all round it
        private readonly InstanceCells[] _cells;
        private readonly BoundingFrustum _frustum = new(Matrix.Identity);

        /// <summary>
        /// <paramref name="planted"/> in the order of its sectors (<see cref="InstanceCells"/>), each tree bounded as
        /// <c>StandTree.fxh</c> stands it: its trunk and crown over its foot, its crown as wide as its mesh reaches
        /// (<paramref name="widest"/>, in crown radii), and as far aside as it leans.
        /// </summary>
        private static StandTree[] LaidOut(List<StandTree> planted, float widest, out InstanceCells cells)
        {
            var centres = new Vector3[planted.Count];
            var radii = new float[planted.Count];
            for (int i = 0; i < planted.Count; i++)
            {
                StandTree tree = planted[i];
                float arm = tree.Shape.Y * widest, half = (tree.Place.W + tree.Shape.X + arm) * 0.5f;
                centres[i] = new Vector3(tree.Place.X + tree.Stance.Z * half, tree.Place.Y + half, tree.Place.Z + tree.Stance.W * half);
                radii[i] = half + arm;
            }
            cells = InstanceCells.Build(centres, radii, out int[] order);
            var laid = new StandTree[planted.Count];
            for (int k = 0; k < order.Length; k++) laid[k] = planted[order[k]];
            return laid;
        }

        /// <summary>
        /// Draws them all through the forest's effect, whose view, projection and light the terrain pass has just set, each
        /// as the runs of its sectors <paramref name="camera"/>'s frustum meets (#1099); the technique, the culling and the
        /// blend it found are put back.
        /// </summary>
        /// <param name="camera">The lens.</param>
        /// <param name="farDetail">Ultra's reach (<see cref="SceneRenderer.FarDetail"/>): the far ring's trees in the near ring's detail.</param>
        public void Draw(Prazsky.Core.Camera.ICamera camera, bool farDetail)
        {
            _frustum.Matrix = camera.View * camera.Projection;

            EffectTechnique technique = _effect.CurrentTechnique;
            RasterizerState raster = _device.RasterizerState;
            BlendState blend = _device.BlendState;
            DepthStencilState depth = _device.DepthStencilState;

            _device.RasterizerState = RasterizerState.CullCounterClockwise;
            _device.BlendState = BlendState.Opaque;
            _device.DepthStencilState = DepthStencilState.Default;
            _effect.CurrentTechnique = _technique;
            _tipLight.SetValue(_tip);

            for (int k = 0; k < _meshes.Length; k++)
            {
                if (_counts[k] == 0) continue;
                _albedo.SetValue(k < BROADLEAVES ? _spruceColor : _broadleafColor);
                _bark.SetValue(k < BROADLEAVES ? _spruceBark : _broadleafBark);
                _technique.Passes[0].Apply();
                IProceduralMesh mesh = _meshes[farDetail ? NearerOf(k) : k];
                _device.Indices = mesh.IndexBuffer;

                //Each run bound from its first instance (not a base instance, which MonoGame's OpenGL ES backend refuses)
                InstanceCells cells = _cells[k];
                int runs = cells.Runs(_frustum);
                for (int r = 0; r < runs; r++)
                {
                    InstanceBinding.Set(_device, mesh.VertexBuffer, 0, _instances[k], cells.RunStart[r]);
                    _device.DrawInstanced(PrimitiveType.TriangleList, 0, 0, mesh.PrimitiveCount, cells.RunCount[r]);
                }
            }

            _effect.CurrentTechnique = technique;
            _device.RasterizerState = raster;
            _device.BlendState = blend;
            _device.DepthStencilState = depth;
        }

        public void Dispose()
        {
            foreach (IProceduralMesh mesh in _meshes) (mesh as IDisposable)?.Dispose();
            foreach (VertexBuffer buffer in _instances) buffer?.Dispose();
        }

        /// <summary>
        /// Where the stand stands, by draw: a jittered grid over the ring from <see cref="ForestFarStandConfig.InnerRadius"/> out,
        /// a finer one inside <see cref="ForestFarStandConfig.NearRadius"/>; open where a broad field says glade, never in a cell
        /// the planted wood stands in nor on the wind turbine's pad (<see cref="ForestTurbineLayout.PAD_RADIUS"/>), spruce or broadleaf by a field a grove or two across, planted a little sunk on the floor
        /// <c>Forest.fx</c> draws, and sorted nearest the arena first so the depth test turns away what the near ones hide.
        /// </summary>
        private static List<StandTree>[] Plant(ForestSceneConfig config, ForestScatter planting)
        {
            ForestFarStandConfig stand = config.FarStand;
            var taken = new HashSet<(int, int)>();
            if (planting != null)
            {
                Take(taken, planting.FineConifers);
                Take(taken, planting.FineBroadleaves);
                Take(taken, planting.FineSnags);
            }

            var rng = new Random(stand.Seed);
            var planted = new List<StandTree>[DRAWS];

            //The wind turbine's pad (#1166): its tower stands on open ground, not through a crown
            Vector2 turbine = ForestTurbineLayout.FootXZ;
            const float PAD2 = ForestTurbineLayout.PAD_RADIUS * ForestTurbineLayout.PAD_RADIUS;
            for (int k = 0; k < planted.Length; k++) planted[k] = new List<StandTree>();

            void Ring(float inner, float outer, float spacing, bool near)
            {
                int cells = (int)MathF.Ceiling(outer / spacing);
                float inner2 = inner * inner, outer2 = outer * outer;
                for (int gz = -cells; gz < cells; gz++)
                    for (int gx = -cells; gx < cells; gx++)
                    {
                        //Every cell rolls its dice whether or not it plants, so a change to one field moves no other tree
                        float jx = (float)rng.NextDouble(), jz = (float)rng.NextDouble();
                        float scaleRoll = (float)rng.NextDouble(), yawRoll = (float)rng.NextDouble();
                        float stretchRoll = (float)rng.NextDouble(), tintRoll = (float)rng.NextDouble();
                        int shape = rng.Next(2);

                        float x = (gx + 0.1f + 0.8f * jx) * spacing, z = (gz + 0.1f + 0.8f * jz) * spacing;
                        float r2 = x * x + z * z;
                        if (r2 < inner2 || r2 >= outer2) continue;
                        if (Vector2.DistanceSquared(new Vector2(x, z), turbine) < PAD2) continue;

                        //Glades and rides: open ground where a broad field is low
                        float glade = 0.5f + 0.8f * ShaderMath.Noise(new Vector2(x * 0.013f + 17.3f, z * 0.013f + 41.9f));
                        if (glade < stand.Glades) continue;
                        if (taken.Contains(((int)MathF.Floor(x / TAKEN_CELL), (int)MathF.Floor(z / TAKEN_CELL)))) continue;

                        //Spruce stands and beech stands, in patches a grove or two across
                        float patch = 0.5f + 0.9f * ShaderMath.Noise(new Vector2(x * 0.009f + 3.1f, z * 0.009f + 77.7f));
                        bool broadleaf = patch < stand.BroadleafShare;

                        float scale = MathHelper.Lerp(stand.MinScale, stand.MaxScale, scaleRoll);
                        float tint = 0.75f + 0.5f * tintRoll;
                        float y = TerrainMirror.Forest(x, z, config) - 0.4f * scale;

                        //Which of the planted wood's variants it is, off the roll that was its stretch, and a few hundredths of lean
                        float lean = 0.05f * (2f * tintRoll - 1f);
                        Matrix world = Matrix.CreateScale(scale) * Matrix.CreateRotationX(lean) * Matrix.CreateRotationY(yawRoll * MathHelper.TwoPi)
                            * Matrix.CreateTranslation(x, y, z);
                        StandTree tree = broadleaf
                            ? StandTree.Broadleaf((int)(stretchRoll * ForestScatterRenderer.BROADLEAF_VARIANTS), world, config.Trees)
                            : StandTree.Spruce((int)(stretchRoll * ForestScatterRenderer.CONIFER_VARIANTS.Length), world, config.Trees);
                        planted[DrawOf(broadleaf, !near, shape)].Add(tree.Tinted(tint));
                    }
            }

            Ring(stand.InnerRadius, stand.NearRadius, stand.Spacing, near: true);
            Ring(stand.NearRadius, stand.OuterRadius, stand.FarSpacing, near: false);

            foreach (List<StandTree> list in planted)
                list.Sort((p, q) => (p.Place.X * p.Place.X + p.Place.Z * p.Place.Z).CompareTo(q.Place.X * q.Place.X + q.Place.Z * q.Place.Z));
            return planted;
        }

        /// <summary>Every far tree's foot and its trunk's height (x, y, z, height), as <see cref="Plant"/> stands them: for the tests.</summary>
        internal static IEnumerable<Vector4> PlacesOf(ForestSceneConfig config, ForestScatter planting)
        {
            foreach (List<StandTree> draw in Plant(config, planting))
                foreach (StandTree tree in draw) yield return tree.Place;
        }

        //The planted wood's cells and their neighbours
        private static void Take(HashSet<(int, int)> taken, ModelInstance[][] buckets)
        {
            foreach (ModelInstance[] bucket in buckets)
                foreach (ModelInstance tree in bucket)
                {
                    int cx = (int)MathF.Floor(tree.World.M41 / TAKEN_CELL), cz = (int)MathF.Floor(tree.World.M43 / TAKEN_CELL);
                    for (int dz = -1; dz <= 1; dz++)
                        for (int dx = -1; dx <= 1; dx++) taken.Add((cx + dx, cz + dz));
                }
        }
    }
}
