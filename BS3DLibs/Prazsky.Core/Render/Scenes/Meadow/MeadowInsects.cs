using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>Which model of the meadow's butterflies and bees is drawn (<see cref="MeadowInsects.ModelFor"/>).</summary>
    internal enum MeadowInsectModel
    {
        /// <summary>None: there are no insects.</summary>
        None,

        /// <summary>The models on a few quads (<see cref="MeadowBees"/>, <see cref="MeadowButterflies"/>), at every distance.</summary>
        Simple,

        /// <summary>The meshes near the lens (<see cref="MeadowInsects"/>), and the simple models past their reach.</summary>
        Detailed,
    }

    /// <summary>
    /// The bumblebees and the butterflies near the lens on High and Ultra (#1421): meshes with heads, legs, fur and veined,
    /// patterned wings (<see cref="MeadowInsectMesh"/>, <c>Meadow/InsectDetail.fxh</c>), in the flights the simple models fly, which
    /// draw the rest of them past <see cref="BEE_GONE"/> and <see cref="BUTTERFLY_GONE"/>.
    /// <para>
    /// <b>Its cells are chosen here, not in the shader.</b> The simple models lay every cell within their reach and let the vertex
    /// shader refuse most of them, for a dozen vertices each; a detailed bee is over four thousand triangles. So a cell is handed over only when
    /// its own roll, and for a bee its flower's, says it keeps one: the shader's integer rolls, the same here to the bit, with
    /// the one that hangs on a noise asked a little generously. What is left to refuse (a flower on the path or on the
    /// island) the shader refuses still. The list is made again only when the lens has come to another cell. And where none of
    /// its cells is within the models' reach, as from the play camera, nothing is drawn: the shader would refuse the same bees one
    /// vertex at a time.
    /// </para>
    /// </summary>
    internal sealed class MeadowInsects : IDisposable
    {
        /// <summary>A bee is the detailed one whole to here from the lens and not at all from <see cref="BEE_GONE"/>, measured to
        /// its own flower; from there on it is under some 18 pixels long at the game's lens and 1080 lines and shows none of it.</summary>
        internal const float BEE_WHOLE = 10f, BEE_GONE = 11.5f;

        /// <summary>The same of a butterfly, measured to its home.</summary>
        internal const float BUTTERFLY_WHOLE = 12f, BUTTERFLY_GONE = 14f;

        //The shaders' own shares and salts, the same (Bees.fxh, Butterflies.fxh)
        internal const float BEE_SHARE = 0.5f, BUTTERFLY_SHARE = 0.16f;
        private const uint BEE_SALT = 1341u, BUTTERFLY_SALT = 1340u;

        //What is added to a flower's chance before its roll is asked, over the last bits the noise may differ by from the GPU's
        private const float CHANCE_MARGIN = 0.01f;

        private static readonly VertexDeclaration CELL_INSTANCE = new(new VertexElement(0, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 1));

        private readonly UploadedMesh _beeBody, _beeWings, _butterflyBody, _butterflyWings;
        private readonly EffectPass _beeBodyPass, _beeWingsPass, _butterflyBodyPass, _butterflyWingsPass;
        private readonly EffectParameter _beeOrigin, _butterflyOrigin;
        private readonly MeadowSceneConfig _meadow;
        private readonly FlowersConfig _flowers;
        private readonly Cells _bees, _butterflies;
        private int _beesDrawn;   //this frame, for their wings

        //One kind's cells round the lens: the offsets that could hold one, those that do, and the buffer they are in
        private sealed class Cells
        {
            public readonly Vector2[] Offsets;
            public readonly Vector2[] Kept;
            public readonly Vector3[] Places;   //the middle of each, on the ground
            public readonly DynamicVertexBuffer Buffer;
            public Vector2 Origin = new(float.NaN);
            public bool Gathered;
            public int Count;

            public Cells(GraphicsDevice device, Vector2[] offsets)
            {
                Offsets = offsets;
                Kept = new Vector2[Math.Max(offsets.Length, MeadowPosy.BUTTERFLY_CELLS.Length)];
                Places = new Vector3[Kept.Length];
                Buffer = new DynamicVertexBuffer(device, CELL_INSTANCE, Kept.Length, BufferUsage.WriteOnly);
            }

            /// <summary>Whether any of them could keep an insect within <paramref name="reach"/> of the lens.</summary>
            public bool AnyWithin(Vector3 lens, float reach)
            {
                for (int i = 0; i < Count; i++)
                    if (Vector3.DistanceSquared(Places[i], lens) < reach * reach) return true;
                return false;
            }
        }

        /// <summary>Builds the meshes and takes the programs, which the effect must carry (<see cref="Has"/>).</summary>
        public MeadowInsects(GraphicsDevice device, Effect effect, MeadowSceneConfig meadow)
        {
            _beeBodyPass = effect.Techniques["MeadowBeeBody"].Passes[0];
            _beeWingsPass = effect.Techniques["MeadowBeeWings"].Passes[0];
            _butterflyBodyPass = effect.Techniques["MeadowButterflyBody"].Passes[0];
            _butterflyWingsPass = effect.Techniques["MeadowButterflyWings"].Passes[0];
            _beeOrigin = effect.Parameters["BeeOrigin"];
            _butterflyOrigin = effect.Parameters["ButterflyOrigin"];
            _meadow = meadow;
            _flowers = meadow.Flowers;

            _beeBody = MeadowInsectMesh.BeeBody().Upload(device);
            _beeWings = MeadowInsectMesh.BeeWings().Upload(device);
            _butterflyBody = MeadowInsectMesh.ButterflyBody().Upload(device);
            _butterflyWings = MeadowInsectMesh.ButterflyWings().Upload(device);

            _bees = new Cells(device, MeadowBlades.Offsets(_flowers.Spacing, BEE_GONE));
            _butterflies = new Cells(device, MeadowBlades.Offsets(MeadowButterflies.BUTTERFLY_CELL, BUTTERFLY_GONE));
        }

        /// <summary>Whether the effect carries the detailed insects' programs: not on OpenGL ES.</summary>
        public static bool Has(Effect effect) => effect.Techniques["MeadowBeeBody"] != null;

        /// <summary>
        /// Which model a tier draws (#1421, the owner's: the simple ones on Medium, the detailed ones on High and Ultra). None
        /// where the effect has no programs for them (a phone) or the field is drawn in its reduced program (Low);
        /// the detailed ones with the finer meshes (<see cref="BackdropServices.FineMeshes"/>).
        /// </summary>
        internal static MeadowInsectModel ModelFor(float sceneDetail, bool fineMeshes, bool hasPrograms) =>
            !hasPrograms || sceneDetail <= 0.5f ? MeadowInsectModel.None
            : fineMeshes ? MeadowInsectModel.Detailed : MeadowInsectModel.Simple;

        /// <summary>The effect's <c>InsectDetail</c>: where each hand-over starts and ends, or nothing where only the simple models
        /// are drawn.</summary>
        internal static Vector4 Reach(MeadowInsectModel model) =>
            model == MeadowInsectModel.Detailed ? new Vector4(BEE_WHOLE, BEE_GONE, BUTTERFLY_WHOLE, BUTTERFLY_GONE) : Vector4.Zero;

        /// <summary>
        /// Draws what stands opaque of them: the bees' bodies, the butterflies' bodies and wings. The effect already holds this
        /// frame's camera, sky, clouds, field, the flowers' stand and the group a close shot gathers (<paramref name="gathered"/>).
        /// </summary>
        public void Draw(GraphicsDevice device, Vector3 lens, float ground, bool bees, bool butterflies, bool gathered)
        {
            _beesDrawn = bees && lens.Y - ground <= BEE_GONE + MeadowBlades.Rise(1) ? KeepBees(lens, gathered) : 0;
            if (_beesDrawn > 0 && !_bees.AnyWithin(lens, BEE_GONE + Slack(_flowers.Spacing))) _beesDrawn = 0;
            int kept = butterflies ? KeepButterflies(lens, gathered) : 0;
            if (kept > 0 && !_butterflies.AnyWithin(lens, BUTTERFLY_GONE + Slack(gathered ? 2f * MeadowPosy.REACH : MeadowButterflies.BUTTERFLY_CELL))) kept = 0;

            device.RasterizerState = RasterizerState.CullCounterClockwise;
            if (_beesDrawn > 0)
            {
                _beeOrigin.SetValue(_bees.Origin);
                Draw(device, _beeBodyPass, _beeBody, _bees, _beesDrawn);
            }
            if (kept > 0)
            {
                _butterflyOrigin.SetValue(_butterflies.Origin);
                Draw(device, _butterflyBodyPass, _butterflyBody, _butterflies, kept);
                device.RasterizerState = RasterizerState.CullNone;
                Draw(device, _butterflyWingsPass, _butterflyWings, _butterflies, kept);
            }
            device.RasterizerState = RasterizerState.CullNone;
        }

        /// <summary>
        /// Draws the bees' wings, a film over whatever stands behind them, so after everything opaque: blended, reading the depth and
        /// not writing it. The bees are those of this frame's <see cref="Draw(GraphicsDevice, Vector3, float, bool, bool, bool)"/>.
        /// </summary>
        public void DrawFilms(GraphicsDevice device)
        {
            if (_beesDrawn == 0) return;

            device.BlendState = BlendState.AlphaBlend;
            device.DepthStencilState = DepthStencilState.DepthRead;
            device.RasterizerState = RasterizerState.CullNone;
            _beeOrigin.SetValue(_bees.Origin);
            Draw(device, _beeWingsPass, _beeWings, _bees, _beesDrawn);
            device.DepthStencilState = DepthStencilState.Default;
            device.RasterizerState = RasterizerState.CullCounterClockwise;
        }

        //How far from the middle of its cell, `cell` units a side, an insect's home may lie: the cell's corner, and how much higher or
        //lower the meadow's ground is there
        internal static float Slack(float cell) => 0.7072f * cell * 1.6f;

        private static void Draw(GraphicsDevice device, EffectPass pass, UploadedMesh mesh, Cells cells, int count)
        {
            device.Indices = mesh.IndexBuffer;
            pass.Apply();
            InstanceBinding.Set(device, mesh.VertexBuffer, 0, cells.Buffer, 0);
            device.DrawInstanced(PrimitiveType.TriangleList, 0, 0, mesh.PrimitiveCount, count);
        }

        private int KeepBees(Vector3 lens, bool gathered)
        {
            //While a close shot gathers them, the cells round the group are asked in place of those round the lens
            Vector2 middle = gathered ? MeadowPosy.CENTRE : new Vector2(lens.X, lens.Z);
            var origin = new Vector2(MathF.Floor(middle.X / _flowers.Spacing), MathF.Floor(middle.Y / _flowers.Spacing));
            if (_bees.Origin == origin && _bees.Gathered == gathered) return _bees.Count;

            int count = 0;
            foreach (Vector2 offset in _bees.Offsets)
                if (KeepsBee(origin + offset, _flowers, gathered)) _bees.Kept[count++] = offset;
            return Fill(_bees, origin, gathered, count, _flowers.Spacing);
        }

        private int KeepButterflies(Vector3 lens, bool gathered)
        {
            //The group's cells are the butterflies' own rolls and stand anywhere (MeadowPosy)
            Vector2 origin = gathered ? Vector2.Zero
                : new Vector2(MathF.Floor(lens.X / MeadowButterflies.BUTTERFLY_CELL), MathF.Floor(lens.Z / MeadowButterflies.BUTTERFLY_CELL));
            if (_butterflies.Origin == origin && _butterflies.Gathered == gathered) return _butterflies.Count;

            int count = 0;
            if (gathered)
                foreach (Vector2 cell in MeadowPosy.BUTTERFLY_CELLS) _butterflies.Kept[count++] = cell;
            else
                foreach (Vector2 offset in _butterflies.Offsets)
                    if (KeepsButterfly(origin + offset)) _butterflies.Kept[count++] = offset;
            return Fill(_butterflies, origin, gathered, count, MeadowButterflies.BUTTERFLY_CELL);
        }

        private int Fill(Cells cells, Vector2 origin, bool gathered, int count, float cell)
        {
            cells.Origin = origin;
            cells.Gathered = gathered;
            for (int i = 0; i < count; i++)
            {
                //The gathered butterflies' homes lie round the group's middle, whichever cells they are the rolls of
                Vector2 at = gathered && cells == _butterflies ? MeadowPosy.CENTRE : (origin + cells.Kept[i] + new Vector2(0.5f)) * cell;
                cells.Places[i] = new Vector3(at.X, TerrainMirror.MeadowGround(at.X, at.Y, _meadow), at.Y);
            }
            if (count > 0) cells.Buffer.SetData(cells.Kept, 0, count, SetDataOptions.Discard);
            return cells.Count = count;
        }

        /// <summary>Whether a butterfly's cell could keep one: <c>ButterflyFlight</c>'s first roll, against the most any cell keeps.</summary>
        internal static bool KeepsButterfly(Vector2 cell) =>
            HashBits(HashSalt(HashCell(cell), BUTTERFLY_SALT), 0, 10) <= 2f * BUTTERFLY_SHARE;

        /// <summary>
        /// Whether a bee's cell could keep one: <c>BeeFlight</c>'s own roll (every flower's does while a close shot
        /// <paramref name="gathers"/>), and whether its flower is there (<c>MeadowFlowerIn</c>), never no where the shader says yes.
        /// </summary>
        internal static bool KeepsBee(Vector2 cell, FlowersConfig flowers, bool gathers)
        {
            uint seed = HashCell(cell);
            if (!gathers && HashBits(HashSalt(seed, BEE_SALT), 0, 10) > BEE_SHARE) return false;

            float drift = MathHelper.Clamp(ShaderMath.Noise((cell + new Vector2(0.5f)) * flowers.Spacing * 0.045f + new Vector2(3.7f)) * 0.5f + 0.5f, 0f, 1f);
            float density = flowers.Density * (0.35f + 2.4f * drift * drift);
            return HashBits(seed, 0, 12) >= 1f - density - CHANCE_MARGIN;
        }

        //Noise.fxh's integer rolls, the same to the bit (HashMix, HashCell, HashSalt, HashBits)
        private static uint HashMix(uint h)
        {
            unchecked
            {
                h ^= h >> 16;
                h *= 0x7feb352du;
                h ^= h >> 15;
                h *= 0x846ca68bu;
                return h ^ (h >> 16);
            }
        }

        internal static uint HashCell(Vector2 cell) => unchecked(HashMix((uint)(int)cell.X * 0x8da6b343u ^ (uint)(int)cell.Y * 0xd8163841u));

        internal static uint HashSalt(uint seed, uint salt) => unchecked(HashMix(seed ^ salt * 0xcb1ab31fu));

        internal static float HashBits(uint h, int first, int count) => ((h >> first) & ((1u << count) - 1u)) / (float)(1u << count);

        public void Dispose()
        {
            _beeBody.Dispose();
            _beeWings.Dispose();
            _butterflyBody.Dispose();
            _butterflyWings.Dispose();
            _bees.Buffer.Dispose();
            _butterflies.Buffer.Dispose();
        }
    }
}
