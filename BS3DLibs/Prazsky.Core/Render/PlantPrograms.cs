using Microsoft.Xna.Framework.Graphics;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The programs of the plant material (<c>Acacia.fx</c>) and which of them a <see cref="ScatterBucket"/> is drawn with: one copy for
    /// <see cref="PlantPass"/> and for the savanna's own draw.
    /// <para>
    /// <b>A bucket runs only the blocks it carries</b>: the stone, the bark's relief and the straw each in a program of its own (#1028,
    /// registers), and <b>the leaf cards and their cut only where the bucket is leaf cards</b> (#1299). A program that may cut a pixel
    /// writes its depth only after it has run, so while the trunks, the bushes and the boulders shared the cards' program they were
    /// shaded in full under whatever stood in front of them.
    /// </para>
    /// <para>
    /// <b>Where the frame supersamples the cards' depth goes first</b> (<see cref="BackdropServices.LaysLeafDepth"/>): <see cref="LeafDepth"/>
    /// cuts them and writes no colour, and they are then shaded under <see cref="ON_LEAF_DEPTH"/>, each visible pixel once.
    /// </para>
    /// </summary>
    internal sealed class PlantPrograms
    {
        /// <summary>What anything without cards, stone, relief or straw is drawn with, and what the one effect every planted scene shares is left on.</summary>
        public EffectTechnique Solid { get; }

        /// <summary>What anything without cards is cast into the sun's map with.</summary>
        public EffectTechnique SolidCaster { get; }

        /// <summary>The leaf cards' depth alone; null where the effect does not compile it (OpenGL ES).</summary>
        public EffectTechnique LeafDepth { get; }

        private readonly EffectTechnique _leaves, _stone, _barkRelief, _straw, _full, _shadowLeaves;

        /// <summary>The depth test a laid card is shaded under: its very own depth, and nothing written. ⚠ Less-or-equal would let a card
        /// fill its own holes back in.</summary>
        public static readonly DepthStencilState ON_LEAF_DEPTH = new()
        {
            DepthBufferEnable = true,
            DepthBufferWriteEnable = false,
            DepthBufferFunction = CompareFunction.Equal
        };

        public PlantPrograms(Effect effect)
        {
            Solid = effect.Techniques["Acacia"];
            _leaves = effect.Techniques["AcaciaLeaves"];
            LeafDepth = effect.Techniques["AcaciaLeafDepth"];
            _stone = effect.Techniques["AcaciaStone"];
            _barkRelief = effect.Techniques["AcaciaBarkRelief"];
            _straw = effect.Techniques["AcaciaStraw"];
            _full = effect.Techniques["AcaciaFull"];
            SolidCaster = effect.Techniques["ShadowCaster"];
            _shadowLeaves = effect.Techniques["ShadowCasterLeaves"];
        }

        /// <summary>Whether a draw lays its leaf cards' depth first: where the frame asks for it and the effect compiles the program.</summary>
        public bool LaysLeaves(BackdropServices services) => services.LaysLeafDepth && LeafDepth != null;

        /// <summary>The program <paramref name="bucket"/> is shaded with.</summary>
        public EffectTechnique For(ScatterBucket bucket)
        {
            if (bucket.Leaves > 0f) return _leaves;
            bool stone = bucket.Stone > 0f, barkRelief = bucket.BarkRelief > 0f, straw = bucket.Straw > 0f;
            int extras = (stone ? 1 : 0) + (barkRelief ? 1 : 0) + (straw ? 1 : 0);
            if (extras > 1) return _full;
            if (stone) return _stone;
            if (barkRelief) return _barkRelief;
            return straw ? _straw : Solid;
        }

        /// <summary>The program <paramref name="bucket"/> is cast into the sun's map with.</summary>
        public EffectTechnique CasterFor(ScatterBucket bucket) => bucket.Leaves > 0f ? _shadowLeaves : SolidCaster;
    }
}
