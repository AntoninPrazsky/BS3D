using BS3D.Effects;
using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The violet veil behind the menu's logo (#1433), on the shape itself: it is strongest at the logo's middle, it has all
    /// but ended a quarter of a half-extent beside the logo and in the empty corners beside the badge, and nothing in it is an
    /// edge or a panel. The figures are shares of its own peak, which <c>TitleWordmark.VEIL_STRENGTH</c> scales. The logo is laid here
    /// from the figures <c>TitleWordmark.PlaceFine</c> lays it by; that class needs a device, so the two are not one.
    /// </summary>
    public class VeilShapeTests
    {
        private const float TUBE = 0.17f, RIM = 0.081f, TRACKING = 0.38f, LINE_GAP = 0.26f, LINE = 1.34f;
        private const float BADGE = 0.95f, BADGE_TRACKING = 0.39f, DISC_MARGIN = 1.1f, DISC_OVERLAP = 0.22f, WAVE = 0.05f;

        private readonly float[] _weights;
        private readonly Vector2 _halfBlock, _halfSquare;

        public VeilShapeTests()
        {
            float bubble = 0.5f * LetterShapes.WordWidth("BUBBLE", TRACKING) + TUBE;
            float shooter = 0.5f * LetterShapes.WordWidth("SHOOTER", TRACKING) + TUBE;
            Vector2 badge = new Vector2(LetterShapes.WordWidth("3D", BADGE_TRACKING) + 2f * TUBE, LINE) * BADGE;
            float disc = DISC_MARGIN * 0.5f * badge.Length() + RIM;
            float discTop = WAVE + 2f * LINE + LINE_GAP - DISC_OVERLAP;
            _halfBlock = new Vector2(shooter, 0.5f * (discTop + 2f * disc + WAVE));

            Vector4[] lines = { Line(bubble, WAVE), Line(shooter, WAVE + LINE + LINE_GAP) };
            _weights = VeilShape.Weights(lines, new Vector3(0f, _halfBlock.Y - discTop - disc, disc), _halfBlock, out _halfSquare);

            Vector4 Line(float halfWidth, float top) =>
                new(-halfWidth - RIM, _halfBlock.Y - top - LINE - RIM, halfWidth + RIM, _halfBlock.Y - top + RIM);
        }

        /// <summary>The weight at a point given in the block's half-extents, x right and y up.</summary>
        private float At(float x, float y)
        {
            Vector2 p = new Vector2(x, y) * _halfBlock;
            int column = (int)((p.X + _halfSquare.X) / (2f * _halfSquare.X) * VeilShape.SIZE);
            int row = (int)((_halfSquare.Y - p.Y) / (2f * _halfSquare.Y) * VeilShape.SIZE);

            return _weights[Math.Clamp(row, 0, VeilShape.SIZE - 1) * VeilShape.SIZE + Math.Clamp(column, 0, VeilShape.SIZE - 1)];
        }

        [Fact]
        public void It_is_strongest_at_the_logos_middle()
        {
            int peak = Array.IndexOf(_weights, 1f);
            Assert.True(peak >= 0, "nothing in the veil weighs 1");

            float x = ((peak % VeilShape.SIZE + 0.5f) / VeilShape.SIZE * 2f - 1f) * _halfSquare.X / _halfBlock.X;
            float y = (1f - (peak / VeilShape.SIZE + 0.5f) / VeilShape.SIZE * 2f) * _halfSquare.Y / _halfBlock.Y;
            Assert.True(MathF.Abs(x) < 0.1f && MathF.Abs(y) < 0.35f, $"the peak stands at {x:0.00}, {y:0.00} half-extents");
            Assert.True(At(0f, 0f) > 0.9f, $"the middle weighs {At(0f, 0f):0.000}");
        }

        /// <summary>
        /// What the owner saw as fog: the veil lying on the scene beside the logo. A quarter of a half-extent beside its widest
        /// line, half of one beside it, and in the box's corners beside the badge, where the logo has no ink. The ellipse this
        /// shape replaced weighs 0.16, 0.02 and 0.19 there on the same square.
        /// </summary>
        [Theory]
        [InlineData(-1.25f, 0f, 0.06f)]
        [InlineData(1.25f, 0f, 0.06f)]
        [InlineData(-1.5f, 0f, 0.01f)]
        [InlineData(1.5f, 0f, 0.01f)]
        [InlineData(-0.85f, -0.85f, 0.06f)]
        [InlineData(0.85f, -0.85f, 0.06f)]
        public void It_has_all_but_ended_beside_the_logo(float x, float y, float most) =>
            Assert.True(At(x, y) < most, $"at {x}, {y} half-extents it still weighs {At(x, y):0.000}");

        [Fact]
        public void Most_of_it_is_gone_where_the_widest_line_ends()
        {
            float edge = MathF.Max(At(-1f, 0.2f), At(1f, 0.2f));

            Assert.True(edge < 0.28f, $"the edge weighs {edge:0.000}");
            Assert.True(edge > 0.1f, $"the edge weighs {edge:0.000}: the ends of the line stand on nothing");
        }

        /// <summary>No edge, no panel: no step from one texel to the next that an eye could follow, and nothing at the square's border.</summary>
        [Fact]
        public void It_has_no_edge()
        {
            const int n = VeilShape.SIZE;
            float steepest = 0f;

            for (int row = 0; row < n; row++)
                for (int column = 0; column < n; column++)
                {
                    float weight = _weights[row * n + column];
                    Assert.InRange(weight, 0f, 1f);
                    if (row == 0 || column == 0 || row == n - 1 || column == n - 1) Assert.Equal(0f, weight);
                    if (column > 0) steepest = MathF.Max(steepest, MathF.Abs(weight - _weights[row * n + column - 1]));
                    if (row > 0) steepest = MathF.Max(steepest, MathF.Abs(weight - _weights[(row - 1) * n + column]));
                }

            Assert.True(steepest < 0.06f, $"the steepest step between two texels is {steepest:0.000}");
        }

        /// <summary>
        /// The veil's strength is the title's arrival alone: handed the step aside as well, a logo small on the camera's close
        /// pass stood on a veil a third as strong, which could not be seen. Read off the source: the front end's screen needs a device.
        /// </summary>
        [Fact]
        public void A_logo_that_steps_aside_keeps_its_veil()
        {
            string screen = File.ReadAllText(Path.Combine(Repository.Root, "Game", "Screens", "BackdropScreen.cs"));
            string title = File.ReadAllText(Path.Combine(Repository.Root, "Game", "Effects", "TitleWordmark.cs"));

            Assert.Matches(new Regex(@"presence:\s*arrival,\s*aside:\s*MathHelper\.Lerp\(1f,\s*WORDMARK_ASIDE_SCALE"), screen);
            Assert.Matches(new Regex(@"VEIL_STRENGTH \* MathHelper\.Clamp\(arrival, 0f, 1f\)"), title);
            Assert.Matches(new Regex(@"BlockVeil\(camera, blockWidth, blockHeight, cap, presence, in blockToWorld\)"), title);
        }
    }
}
